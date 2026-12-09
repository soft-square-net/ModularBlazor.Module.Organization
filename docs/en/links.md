# Tenant links

[العربية](../ar/links.md)

A **tenant link** joins two sibling tenants of the same org: a unit of one tenant (`fromSeedId`, `fromUnitId`, the side
that asks) connects to a unit of another (`toSeedId`, `toUnitId`, the side that decides). While it is **Active**, its
**capabilities** say what the From tenant may do with the To tenant, and its **settings** tune it. The first users are
the Archiving module (a publication deposits into and reads from the central archive) and Storage (quotas).

A link also carries the platform's own ids of the two tenants: `fromDeploymentId`, `fromTenantId`, `toDeploymentId` and `toTenantId` (the values of a token's tenant claim and of a deployment's seeds). Compare these, not the seed ids, with your own tenant. They are null for a link an older Organization service wrote, until it changes.

## States

```
Requested ──accept──► Active ──revoke──► Revoked
    └──────decline──► Declined
```

| State | Meaning |
| --- | --- |
| `Requested` | one tenant asked (`requestedAt`) |
| `Active` | the other accepted (`decidedAt`) |
| `Declined` | the other declined (`decidedAt`) |
| `Revoked` | an active link was ended (`revokedAt`) |

Only a requested link can be accepted or declined, and only an active one revoked. A link always joins two different
tenants. A link allows nothing unless it is `Active`; revoking stops what it allowed at once and never erases what it
was.

## Capabilities and settings

| Capability | The From tenant may |
| --- | --- |
| `archive.deposit` | deposit files into the To tenant's archive |
| `archive.read` | browse, request and download from the To tenant's archive |

Accepting may give **fewer** capabilities than were asked for, never more. The To side can change them later (**Edit**).

| Setting | Meaning |
| --- | --- |
| `defaultVisibility` | `owner`, `publications` or `organization`: who sees what the From tenant deposits, unless its owner says otherwise |
| `collectionQuotaBytes` | a quota for the From tenant's collection at the To tenant; empty means none |

## Who may do what

The permission is `org.links.manage` on the unit (it covers the unit's subtree; customer admins always may; the new
**Unit admin** position includes it).

| Action | Needs `org.links.manage` on |
| --- | --- |
| Request | the From unit |
| Accept, decline, change | the To unit |
| Revoke | the To unit or the From unit |

Each unit's tenant is the one it owns or inherits; a unit outside any tenant cannot be linked. Two units cannot have a
requested or active link at the same time.

## API

On the central service (`/api/organization/orgs/{orgId}`):

| Call | |
| --- | --- |
| `GET /links` | the org's links |
| `POST /links` | request (`fromUnitId`, `toUnitId`, `capabilities`, `settings`) |
| `POST /links/{id}/accept` | accept, optionally with fewer `capabilities` |
| `POST /links/{id}/decline` | decline |
| `PUT /links/{id}` | change the capabilities and settings of a requested or active link |
| `POST /links/{id}/revoke` | revoke |

On every deployment, from the replica: `GET /api/organization/local/links`, and `IUnitDirectory.LinksAsync()` (the
links that name the current tenant). A module checks a link with `link.Allows(LinkCapabilities.ArchiveRead)`
(`Organization.Contracts`), which is true only for an `Active` link that carries it.

## Feed and replica

Each change is an `org.tenant-link-changed.v1` event in the org's feed, with the state, the capabilities, the settings
and the times. A deployment's connector keeps the links that name its tenant's seed in the replica and republishes the
event in that tenant, so both tenants follow a link while the central service is down.

## The page

**Administration > Tenant links** lists the links with what each allows. **Request a link** asks from a unit you manage;
the To side's managers see **Accept**, **Decline** and **Edit**; either side sees **Revoke** on an active link.
