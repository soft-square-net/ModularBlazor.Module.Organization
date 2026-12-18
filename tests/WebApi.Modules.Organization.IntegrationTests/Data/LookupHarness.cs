using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Lookups;

namespace soft.square.net.WebApi.Modules.Organization.IntegrationTests.Data;

/// <summary>
/// Runs a module's <see cref="ILookupModule"/> without the platform host, which is not a package. It records each
/// definition and checks it the way the host does when it installs and activates the module: names, scalar properties,
/// a nullable tree parent, a key and a text, a declared permission. It then builds the same queries the host builds:
/// one tree level (<c>parent</c>), <c>hasChildren</c> and key resolution, so they run against the real replica.
/// </summary>
public sealed class LookupHarness : ILookupBuilder
{
    private readonly Dictionary<string, ILookupCheck> _lookups = new(StringComparer.Ordinal);

    public LookupHarness(ILookupModule module, IEnumerable<string> declaredPermissions)
    {
        module.Register(this);
        var permissions = declaredPermissions.ToHashSet(StringComparer.Ordinal);
        foreach (var (name, lookup) in _lookups) lookup.Check(name, permissions);
    }

    public IReadOnlyCollection<string> Names => _lookups.Keys;

    public ILookupDefinitionBuilder<T> For<T>(string name) where T : class
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[a-z0-9-]+$")) throw new ArgumentException($"Bad lookup name '{name}'.");
        if (_lookups.ContainsKey(name)) throw new ArgumentException($"Lookup '{name}' is registered twice.");
        var definition = new Definition<T>();
        _lookups[name] = definition;
        return definition;
    }

    public Definition<T> Get<T>(string name) where T : class => (Definition<T>)_lookups[name];

    private interface ILookupCheck
    {
        void Check(string name, IReadOnlySet<string> permissions);
    }

    public sealed class Definition<T> : ILookupDefinitionBuilder<T>, ILookupCheck where T : class
    {
        private readonly Dictionary<string, LambdaExpression> _texts = new(StringComparer.Ordinal);
        private readonly List<string> _properties = [];

        public LambdaExpression? KeyExpression { get; private set; }
        public LambdaExpression? TextExpression { get; private set; }
        public PropertyInfo? Parent { get; private set; }
        public string? ParentKind { get; private set; }
        public List<(string Property, string? Label, string? ValueLookup)> Filters { get; } = [];
        public string? RequiredPermission { get; private set; }
        public Func<IServiceProvider, IQueryable<T>>? SourceFactory { get; private set; }

        public LambdaExpression? TextFor(string culture) => _texts.GetValueOrDefault(culture);

        public ILookupDefinitionBuilder<T> Key<TKey>(Expression<Func<T, TKey>> key) { KeyExpression = key; return this; }
        public ILookupDefinitionBuilder<T> Text(Expression<Func<T, string>> text) { TextExpression = text; return this; }
        public ILookupDefinitionBuilder<T> Text(string culture, Expression<Func<T, string>> text) { _texts[culture] = text; return this; }
        public ILookupDefinitionBuilder<T> TextField(string property) { _properties.Add(property); return this; }
        public ILookupDefinitionBuilder<T> Render(Func<LookupItem, string> render) => this;
        public ILookupDefinitionBuilder<T> FieldLabel(string property, string culture, string label) => this;
        public ILookupDefinitionBuilder<T> ColumnDisplay(string property, string display) => this;
        public ILookupDefinitionBuilder<T> SearchOn(params string[] properties) { _properties.AddRange(properties); return this; }
        public ILookupDefinitionBuilder<T> Where(Expression<Func<T, bool>> predicate) => throw new InvalidOperationException("A fixed filter also hides stored keys; these lookups scope in their source.");
        public ILookupDefinitionBuilder<T> OrderBy<TValue>(Expression<Func<T, TValue>> order, bool descending = false) => this;
        public ILookupDefinitionBuilder<T> ParentField(string property) { Parent = Property(property); ParentKind = "dependent"; return this; }

        public ILookupDefinitionBuilder<T> Hierarchy(string parentProperty, string? leafProperty = null)
        {
            Parent = Property(parentProperty);
            if (Parent.PropertyType.IsValueType && Nullable.GetUnderlyingType(Parent.PropertyType) is null)
                throw new ArgumentException($"The parent property '{parentProperty}' must be nullable.");
            ParentKind = "tree";
            return this;
        }

        public ILookupDefinitionBuilder<T> FilterOn(string property, string? label = null, string? valueLookup = null)
        {
            Property(property);
            Filters.Add((property, label, valueLookup));
            return this;
        }

        public ILookupDefinitionBuilder<T> Columns(params string[] properties) { _properties.AddRange(properties); return this; }
        public ILookupDefinitionBuilder<T> Permission(string permission) { RequiredPermission = permission; return this; }
        public ILookupDefinitionBuilder<T> Label(string label, string? description = null) => this;
        public ILookupDefinitionBuilder<T> Source(Func<IServiceProvider, IQueryable<T>> source) { SourceFactory = source; return this; }
        public ILookupDefinitionBuilder<T> FoldArabic() => this;

        void ILookupCheck.Check(string name, IReadOnlySet<string> permissions)
        {
            foreach (var property in _properties) Property(property);
            if (KeyExpression is null) throw new ArgumentException($"Lookup '{name}' has no key.");
            if (TextExpression is null) throw new ArgumentException($"Lookup '{name}' has no text.");
            if (RequiredPermission is { } p && !permissions.Contains(p))
                throw new ArgumentException($"Lookup '{name}' requires '{p}', which is not declared in the manifest.");
        }

        /// <summary>One tree level: the roots without <paramref name="parent"/>, else the items under it (key, text).</summary>
        public async Task<List<(string Key, string Text, bool HasChildren)>> LevelAsync(IServiceProvider services, string? parent, string culture = "en")
        {
            var source = SourceFactory!(services);
            var x = Expression.Parameter(typeof(T), "x");
            var property = Expression.Property(x, Parent!);
            Expression value = parent is null ? Expression.Constant(null, property.Type) : Expression.Constant(Parse(parent, property.Type), property.Type);
            var level = source.Where(Expression.Lambda<Func<T, bool>>(Expression.Equal(property, value), x));
            return await RowsAsync(level, source, culture);
        }

        /// <summary>The items with these keys (as <c>/keys</c> resolves them).</summary>
        public async Task<List<(string Key, string Text, bool HasChildren)>> ResolveAsync(IServiceProvider services, IEnumerable<string> keys, string culture = "en")
        {
            var source = SourceFactory!(services);
            var x = Expression.Parameter(typeof(T), "x");
            var key = Rebind(KeyExpression!, x);
            var list = typeof(List<>).MakeGenericType(key.Type);
            var values = (System.Collections.IList)Activator.CreateInstance(list)!;
            foreach (var k in keys) values.Add(Parse(k, key.Type));
            var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [key.Type], Expression.Constant(values, list), key);
            return await RowsAsync(source.Where(Expression.Lambda<Func<T, bool>>(contains, x)), source, culture);
        }

        private async Task<List<(string Key, string Text, bool HasChildren)>> RowsAsync(IQueryable<T> query, IQueryable<T> source, string culture)
        {
            var x = Expression.Parameter(typeof(T), "x");
            var key = Expression.Convert(Rebind(KeyExpression!, x), typeof(object));
            var text = Rebind(TextFor(culture) ?? TextExpression!, x);
            Expression hasChildren = Expression.Constant(false);
            if (ParentKind == "tree")
            {
                var c = Expression.Parameter(typeof(T), "c");
                var parent = Expression.Property(c, Parent!);
                var k = Rebind(KeyExpression!, x);
                var match = Expression.Equal(parent, k.Type == parent.Type ? k : Expression.Convert(k, parent.Type));
                hasChildren = Expression.Call(typeof(Queryable), nameof(Queryable.Any), [typeof(T)], source.Expression, Expression.Quote(Expression.Lambda(match, c)));
            }
            var row = Expression.New(typeof(Row).GetConstructors()[0], key, text, hasChildren);
            var rows = await query.Select(Expression.Lambda<Func<T, Row>>(row, x)).ToListAsync();
            return [.. rows.Select(r => (Format(r.Key), r.Text, r.HasChildren)).OrderBy(r => r.Text, StringComparer.Ordinal)];
        }

        private static PropertyInfo Property(string name) =>
            typeof(T).GetProperty(name) is { } p && (p.PropertyType.IsValueType || p.PropertyType == typeof(string))
                ? p
                : throw new ArgumentException($"'{name}' is not a scalar property of {typeof(T).Name}.");

        private static Expression Rebind(LambdaExpression lambda, ParameterExpression x) => new Swap(lambda.Parameters[0], x).Visit(lambda.Body);

        private static object Parse(string text, Type type)
        {
            var t = Nullable.GetUnderlyingType(type) ?? type;
            return t == typeof(Guid) ? Guid.Parse(text) : Convert.ChangeType(text, t, CultureInfo.InvariantCulture);
        }

        private static string Format(object? value) => value switch
        {
            null => "",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };
    }

    public sealed record Row(object? Key, string Text, bool HasChildren);

    private sealed class Swap(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
