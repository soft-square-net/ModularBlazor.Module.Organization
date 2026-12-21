# Legal entity

[العربية](../ar/legal-entity.md)

A tenant's **legal entity** says who runs its news site in law: the names, the registration, the address, the domain,
the person responsible and a contact mailbox. The Social module reads it to generate the tenant's privacy, terms and
data-deletion pages and to decide whether its **Connect** buttons may be used. There is **one record per tenant** (per
tenant seed). A tenant that never filled it in has an empty record (version 0) and keeps working.

## Fields

| Field | Rule |
| --- | --- |
| `legalNameAr`, `legalNameEn` | at most 200 characters each; one of the two is needed to be complete |
| `displayNameAr`, `displayNameEn` | the name readers see; at most 200 characters; one of the two is needed |
| `registrationNumber` | registration or licence number, at most 100 characters |
| `taxId` | at most 100 characters; optional even for a complete record |
| `countryCode` | ISO 3166-1 alpha-2, two letters, stored in upper case (`EG`, `SA`) |
| `address` | at most 500 characters |
| `domains` | a list of `{ domain, isPrimary }`: up to 20 host names, each stored in lower case, no `https://`, port or path (`news.example.com`); Arabic domains and `xn--` forms are accepted. Duplicates and blanks are dropped. At most one is flagged primary (two is a 400); none flagged makes the first one primary. The read record also has `primaryDomain` |
| `responsibleUnitId` | the unit whose head is responsible: the press-owner unit; empty means the org's root unit (the Organization head) |
| `responsiblePersonId` | a person picked instead of the unit's head; empty follows the head |
| `signerUnitId` | the unit whose head signs the platform apps' developer terms (Meta, Google); empty finds the org's Development unit (see below) |
| `contactEmail` | one shared role mailbox (`legal@`, `press@`), at most 254 characters, stored in lower case |
| `contactPhone` | an optional `+`, then digits, spaces, dashes and brackets; 5 to 15 digits |
| `privacyPolicyUrl`, `termsUrl`, `dataDeletionUrl` | absolute `https://` addresses, at most 500 characters; optional, the Social module may fill them in once it publishes the pages |

A blank text clears the field. A save with a wrong value is refused whole (400, the message names the field).

**The responsible person** is the head of the chosen unit, or the person picked. The head is the person with a current
membership of that unit whose position is `head`, else `manager`, else `unit-admin` (the primary membership first, then the
longest-serving). The record keeps the name it resolved **at the last save**, and that is what each tenant's replica shows:
if the head changes, save the record again (with nothing else changed it is a new version, in the history as "refreshed").

**The signer** (`signer` on the record, `SignerDto`) is the head of the signer unit, worked out the same way as the responsible
person, with the position title (English and Arabic), the unit and its name. With no `signerUnitId` the org's **Development
unit** is used, found by two rules in order (the first match, shallowest then by path, wins): `category`, a unit tagged,
categorised or typed `development` (any case); then `name`, a unit named "Development" (a whole word) or whose Arabic name has
"تطوير". `signer.unitRule` says which rule found it (`chosen`, `category` or `name`). The signer is null when no unit is found or
its unit has no head. The central service shows it as of now when the record is read; the tenants' replicas show it as of the last
save, like the responsible person, so save again after the head changes. The signer is **not** required by `Missing`; use
`LegalEntityCompleteness.MissingForPlatformApps(entity)` for tenants that own platform apps: `Missing` plus `Signer`.

## Who may do what

| | Needs |
| --- | --- |
| Read the record and its history | `org.legal-entity.read` or `org.legal-entity.manage` on the tenant's root unit; customer admins and platform admins always |
| Save it | `org.legal-entity.manage` on the tenant's root unit; customer admins and platform admins always |
| Read it **in the tenant** (`local/legal-entity`, `ILegalEntityReader`) | any signed-in caller of the tenant (as with links: it is what the tenant's modules read) |

The Unit admin position of **new** orgs includes both permissions. Existing positions are not changed: add the
permissions to a position yourself (Positions page).

## The API

Under `/api/organization` (central service):

| Route | What |
| --- | --- |
| `GET /orgs/{orgId}/seeds/{seedId}/legal-entity` | the record; an empty one (`version` 0) while none was saved, with the responsible person worked out now |
| `PUT /orgs/{orgId}/seeds/{seedId}/legal-entity` | saves it; the body carries the `version` read (409 if it changed since) |
| `GET /orgs/{orgId}/seeds/{seedId}/legal-entity/audit?take=` | who saved, when, the version and each changed field with its old and new value, newest first |
| `GET /local/legal-entity` | in every deployment, for the current tenant, from its replica; 404 when the tenant was not created from an org's seed |

Every save appends an `org.legal-entity-changed.v1` event to the org's feed (the whole record), in the same database save
as the change and the audit entry. Each tenant's replica keeps the record of its own seed only.

## Reading it from another module

Reference the `soft.square.net.Organization.Contracts` package (no dependencies):

```csharp
using soft.square.net.Organization.Contracts;

// the HttpClient's base address ends with the module route (https://gateway/api/organization/) and sends the tenant and the caller's token
ILegalEntityReader reader = new HttpLegalEntityReader(http);
LegalEntityDto? entity = await reader.GetAsync(ct);          // null: the tenant has no org seed; version 0: nothing filled in yet

IReadOnlyList<string> missing = LegalEntityCompleteness.Missing(entity, requirePageUrls: true);
// e.g. ["LegalName", "ContactEmail", "PrivacyPolicyUrl"]: names from LegalEntityFields; empty means ready
```

`LegalEntityCompleteness.Missing` requires a legal name and a display name (Arabic or English), the registration number,
the country, the address, at least one domain, a responsible person and the contact email; the three page URLs only with
`requirePageUrls`. The tax id and the phone are never required. The record has no secrets and the contract no email address
of a person: `ResponsiblePersonDto` is the name, the unit and whether it was picked by hand.

## The page

**Organization → Legal entity** (`/organization/legal-entity`): pick the tenant, fill the form (Arabic and English, right to
left where the text is Arabic), see what is still missing, save, and open the history. Without the manage permission the
form is read-only.
