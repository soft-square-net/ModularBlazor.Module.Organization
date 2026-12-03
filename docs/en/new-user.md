# New user (an account that can sign in)

[العربية](../ar/new-user.md)

**People → New user…** creates someone who has no account yet: the account in the identity service, the person in the
organization, and a one-time link where they choose their password. Use **Add person** for someone who has an account
already.

## What it does

1. Invites the address into the **current tenant** (the tenant of your sign-in) on the identity service:
   `POST api/admin/tenants/{tenant}/members {email, role, displayName}` (Identity client, your own token). An unknown
   address gets a new account without a password, and the answer carries its `setPasswordLink {url, expiresAt}`.
2. Adds the person to the org: this deployment's issuer and the account's user id (`sub`), the display name and the
   address. Their memberships and positions are added as usual (**Add membership**).
3. Shows the link with a **Copy** button. **No email is sent yet**: give the link to the person yourself. On it they
   set a password (English or Arabic), are signed in, and accept the invitation on the identity service's Invitations
   page. The link works once, until it expires (3 days by default, `Identity:SetPasswordLinkLifetime` of the identity
   service).

An address that has an account already is invited instead (no link): they accept the next time they sign in. One that
is a member of the tenant already is refused: pick them with **Add person**. If the account is invited but adding the
person fails, the dialog says so and still shows the link; add the person with **Add person**.

## Who sees it

The button shows next to **Add person** when all of these hold:

- you hold `org.members.manage` somewhere in the org (as for **Add person**);
- you are signed in for a tenant (the token's `tenant` claim);
- the identity service lets you manage that tenant's members: a **platform admin**, or an **admin of the tenant**
  (`tenant-admin`) whose token is for it. The page asks once, by reading the member list
  (`GET api/admin/tenants/{tenant}/members`).

The Organization module's own permissions never create accounts: the identity service decides, with your token.
**Role in the tenant** is the identity service's role (`member`, or `tenant-admin` who manages the tenant's members);
what someone may do in the org comes from their memberships and positions.

## A lost or expired link

**Administration → Members** (Module.Admin) has the row action **New set-password link** for an account that has no
password yet; earlier links stop working. A tenant admin gets one only for an account of that tenant alone; for an
account invited to other tenants too, a platform admin issues it.

Needs the platform's identity service with set-password links (ModularBlazor.Platform PR #120 or later).

## Checking it

1. Sign in for a tenant as its admin (or as a platform admin with a tenant chosen), open **Organization → People**:
   **New user…** is next to **Add person**. As an org manager who is not a tenant admin, it is not there.
2. Enter an address nobody uses, a name and the role, **Create**: the person is in the list, the dialog shows the link.
3. **Copy**, open the link in a private window: set a password, then **Join** the tenant on Invitations.
4. Switch the UI to Arabic: the dialog reads right to left, the link and the address stay left to right.
