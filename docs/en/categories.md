# Post categories

[العربية](../ar/categories.md) · [Operator docs](README.md)

A **Section** (any unit type that holds categories) lists the post categories it serves: at least one. Other units
hold none. A unit above Sections serves the union of the categories of the Sections below it in the tenant.

## Categories are Taxonomies terms

A Section's categories are **Taxonomies term ids** (`"42"`). Content's categories are terms too: a Content category's
id is its term's id, and one term can be a category of several presses. So a post's categories are term ids, and they
compare with a Section's as they are, with no translation.

| | |
| --- | --- |
| Picking | On the Units page, **Choose terms…** opens the Taxonomies dialog `Module.Taxonomies/pick-terms` (by id: Organization has no reference to Taxonomies). Several terms can be chosen. |
| Names | The chips show the terms' names, read from `GET api/taxonomies/terms/lookup?ids=…` through the gateway in the current tenant (it needs `taxonomies.read`). |
| Unknown ids | A saved id that Taxonomies does not know (a removed term, or a Content category id from before categories were terms, such as `sports`) stays as a chip marked **Unknown**: nothing is dropped silently. Remove it with ✕ and choose a term. |
| Without the dialog | When the user's catalog has no Taxonomies dialog, term ids (whole numbers) can be typed. |

### Sections saved before terms

There is **no data migration**. A Section that still holds Content category ids of old keeps them, and they keep
matching posts of those old categories (whose ids are the same strings). The Units page marks them unknown; an admin
replaces them with terms when editing the Section. A Section that holds `*` needs nothing.

## All categories: `*`

Some Sections serve every category, for example Multimedia or SEO. Such a Section holds the wildcard `*`, alone:

| Rule | |
| --- | --- |
| `*` stands alone | `["*"]` is valid; `["*", "<id>"]` is refused ("can't be combined with other categories") |
| Sections only | a unit whose type holds no categories can't hold `*` either |
| A parent's categories | `["*"]` when any Section below it holds `*`; otherwise the union of the ids |

The wildcard travels as is: in the management API (`OrgUnitDto.Categories`), in the unit events
(`OrgUnitSnapshot.Categories`), in the replica, and in the local API
(`GET /api/organization/local/units/{unitId}/categories`, `IUnitDirectory.CategoriesOfAsync`). The Units page shows
it as **All categories**; in the editor, **All categories** replaces any picked categories, and choosing terms
replaces it.

## For consumers

A module that checks a post's category (a term id) against a unit's categories must treat `*` as a match for any category. For
example, the Elsa check `EnsurePostInUnitCategories` passes a post of any category in a unit whose categories are
`["*"]`. Use `UnitCategories.Covers(categories, categoryId)` from `soft.square.net.Organization.Contracts`;
`UnitCategories.All` is the wildcard and `UnitCategories.IsAll` tests for it. A consumer that lists the categories
(a picker, a filter) shows `*` as "All categories", not as a category id.
