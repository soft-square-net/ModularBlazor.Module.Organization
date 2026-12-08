# Lookups

The module serves four Platform lookups, from the current tenant's replica. Other modules use them to pick units,
positions and people with the MudTail picker controls, so nobody types an id.

Each lookup is at `GET /api/organization/lookups/{name}` (also `.../keys` and `POST .../query`). Each one needs
`org.read`.

| Lookup | Key | Text | Tree | Filters |
| --- | --- | --- | --- | --- |
| `organization.units` | the unit id | the unit's name (en, ar) | yes, by parent unit | `typeKey` (the unit type's key) |
| `organization.unit-paths` | the unit's path | the unit's name (en, ar) | yes, by parent path | `typeKey` |
| `organization.positions` | the position key | the position's name (en, ar) | no | none |
| `organization.people` | the user id | the display name | no | `unit`, `unitTree`, `position` |

## Who sees what

- The unit lookups list the tenant's own units: its root unit and the units below it. The org's root and the units of
  other tenants are never listed.
- A caller with a tenant-wide `org.read` grant sees all of them. A caller whose grant is on some units sees those units
  and the units below them only. The people lookup uses the same rule (`ReadableUnits` in the code).
- Keys follow the same rule. A key the caller may not read does not resolve for that caller.

## The unit tree

- Without `parent`, `organization.units` lists the top units the caller may read. With `parent={unitId}`, it lists the
  units one level below. Each item says `hasChildren`, so a cascade knows when to stop.
- For a caller who reads only Sports, Sports is the top of the tree, even though it has a parent.
- The tree uses the replica's `ParentId` column, which is indexed. No migration was needed.

## Paths: "Unit and sub-units"

A unit path lists the ids from the root to the unit. `startsWith` a unit's path selects that unit and the units below
it. `organization.unit-paths` is the same tree as `organization.units`, but its key is the path. Pick from it when a
filter compares paths.

## The people filters

The filters of `organization.people` are picked, never typed:

| Filter | Pick from | Operator |
| --- | --- | --- |
| `unit` (Unit) | `organization.units` | `eq` |
| `unitTree` (Unit and sub-units) | `organization.unit-paths` | `startsWith` |
| `position` (Position) | `organization.positions` | `eq` |

## Gone items

- A removed unit leaves the replica, so its key no longer resolves. A unit is removed only when it has no children and
  no memberships.
- Positions are never removed, so a stored position key always resolves.
- No lookup uses a fixed `Where`, which would also hide stored keys.

## Unit types

Unit types are not in the replica: a unit holds only its type's key. So the `typeKey` filter is typed, and there is no
`organization.unit-types` lookup yet.
