# User picker

[العربية](../ar/user-picker.md)

Forms that hold a user (an assignee, shift members, a post's staff authors) use the platform's `UserField`: type a name,
or **Browse…** for a picker dialog. The field always stores the **user id** (the token's `sub`) and shows the person's
name. From platform 1.0.0-preview.15, Organization provides that dialog for the users who may read the organization.

## Which dialog opens

| The user | Gets |
| --- | --- |
| holds `org.read` in some scope of the tenant (a tenant grant, or a position's grant on a unit) | `Module.Organization/pick-person` (this module) |
| does not | `platform/pick-user` (the host's member search) |

The dialog declares `Provides = ["picker:user"]` and `Permissions = ["org.read"]`. Callers ask for the capability, never
for the id, so no form changes when Organization is installed or removed. The type-ahead in `UserField` always uses
the platform's member search; unit filtering is only in the dialog.

## The dialog

Two tabs share one selection (one person, or several with checkboxes):

- **Organization**: the tenant's people with a current membership (`From <= now < To`), each once. Filter by
  **unit** (with **Include sub-units**, on by default), **position** and **name**. Each row shows the unit and position
  of the membership that matched (the primary one first, then the oldest).
- **All members**: the platform's member search, as the host's picker shows it (members who have no membership too).

Marks on a row:

| Mark | Meaning | Pickable |
| --- | --- | --- |
| Suspended | a member of the tenant who was suspended (they may come back) | yes |
| No account | a person of the org who is not a member of this tenant (never signed in here, or another issuer) | no: a form would show them as "Unknown user" |

A field opened with a unit (`UnitId`) starts in that unit. Ids passed as already selected that are not members any
more are dropped, as in the host's picker.

## Who sees what

- **Units.** The Organization tab searches only the units the user holds `org.read` on (on the unit or above it), or
  every unit with a tenant-wide grant: the same rule as a unit's members (`GET /local/units/{id}/members`). Choosing a
  unit outside them answers 403.
- **Email addresses** are never read from Organization's own data for the picker. The module asks the platform's member
  search (`IUserSearch`) for the page's user ids; the WebApi includes addresses only for users who hold
  `users.email.read` (not while acting as another user). Without it, names only, in both tabs.
- **Status** (active or suspended) also comes from the member search. If the identity service does not answer, the
  Organization tab says so (503) instead of guessing.

## Routes and lookup

| Route (under `/api/organization`, tenant required) | What |
| --- | --- |
| `POST local/people/search` `{q, unitId, includeSubUnits, positionKey, skip, take ≤ 50}` | `{items: [{userId, displayName, email, status, unitId, unitNameEn, unitNameAr, positionKey, positionNameEn, positionNameAr}], hasMore, emailsIncluded}`; status is `Active`, `Suspended` or `NoAccount` |
| `GET local/people/positions` | the org's positions `{key, nameEn, nameAr}` (`org.read` somewhere) |
| `GET lookups/people` (lookup `organization.people`) | for other modules' autocompletes and filters (below) |

The lookup `organization.people` (key = user id, text = display name) lists the same people for any lookup picker, with
the columns `unitName`, `unitNameAr`, `position`, `positionName`, `positionNameAr` of each person's primary membership
(else the oldest current one). Its filters are `unit` (eq, picked from `organization.units`), `unitTree`
(startsWith a unit's path, picked from `organization.unit-paths`: that unit and the units below it) and `position`
(eq, picked from `organization.positions`); see [Lookups](lookups.md); they apply to that one membership, so a
person found in a second unit only is not matched by it. It needs `org.read` and lists only the units the caller may
read. It has **no email addresses and no status**: use the dialog (or the platform's member search) for those.

## Organization's own forms

- **Organizations → Customer admins**: a user field (several people) for members of this tenant, saved with this
  deployment's issuer. **Other identity…** adds the typed issuer and subject boxes for users of another deployment;
  saved admins of another issuer are shown that way.
- **People → Add person**: the user is picked from the platform's member search only (they are not in the org yet),
  with **Browse…** opening `platform/pick-user` directly. The name, and the email address when the user may see it,
  fill the empty boxes. **Other identity…** gives the typed issuer and subject instead.
- **People → Add membership → Person** and **Tenant seeds → Tenant admins** (several): an autocomplete over the org's people
  (name, email address or user id), since a membership or a seed admin is someone already in the org. Someone not
  listed is added first with **Add person**, or, without an account yet, with **New user…** ([New user](new-user.md)).

## Checking it

1. Sign in as a user with `org.read` (an org admin's position, or a tenant grant), open a form with a user field, click
   **Browse…**: the dialog has the tabs **Organization** and **All members**.
2. Sign in as a member without `org.read`: **Browse…** opens the host's picker (one list, no tabs).
3. With `users.email.read`, rows show addresses; without it, names only.
4. Switch the UI to Arabic: the dialog mirrors (right to left), unit and position names are the Arabic ones.
