# Set up the Keycloak client

Chalker signs athletes in with OpenID Connect against Keycloak, as a confidential client ([ADR 0004](../explanation/adr/0004-oidc-server-side-session-and-group-gate.md)). Only members of one organization get in ([ADR 0051](../explanation/adr/0051-access-by-keycloak-organization.md)). This is done once by the operator, in the Keycloak admin console of the realm Chalker uses.

The values below assume the public URL `https://chalker.hoareau-marion.eu`; replace it with the value of `Chalker__PublicUrl`.

## 1. Create the client

**Clients → Create client**

| Setting | Value |
| --- | --- |
| Client type | OpenID Connect |
| Client ID | `chalker` |
| Client authentication | On (confidential client) |
| Authentication flow | Standard flow only. Turn off Direct access grants, Implicit flow, Service accounts, OAuth 2.0 Device Authorization Grant |
| Root URL | `https://chalker.hoareau-marion.eu` |
| Valid redirect URIs | `https://chalker.hoareau-marion.eu/signin-oidc` |
| Valid post logout redirect URIs | `https://chalker.hoareau-marion.eu/signout-callback-oidc` |
| Web origins | `https://chalker.hoareau-marion.eu` |

Then, in the client's **Advanced** tab, set **Proof Key for Code Exchange Code Challenge Method** to `S256`, so Keycloak refuses an authorisation request without PKCE.

Copy the secret from the **Credentials** tab: it is `Chalker__Auth__ClientSecret`.

## 2. Create the organization

1. **Realm settings → General**: turn **Organizations** on.
2. **Organizations → Create organization**:

| Setting | Value |
| --- | --- |
| Name, Alias | `chalker` (the alias is the value of `Chalker__Auth__RequiredGroup`) |
| Domains | Empty |
| Redirect URL | `https://chalker.hoareau-marion.eu/`, where someone lands after signing up from an invitation |

3. Leave **Realm settings → Login → User registration** off: an invitation opens the sign-up form without it.

Then [invite the athletes](invite-an-athlete.md). Invitations are sent by email, so **Realm settings → Email** must be filled in.

## 3. Put the organization in the ID token

Chalker reads the membership from the ID token only, and does not ask for the scope that holds it.

**Clients → chalker → Client scopes**: set `organization` to **Default**. It is a scope Keycloak provides; add it if it is not in the list. Keep its mapper, **Organization Membership**, as it is: without the organization's id and attributes, the claim is a list of aliases.

Chalker also asks for the `profile` and `email` scopes, to name athletes and to sign bug reports. Keep both in the client's default client scopes, as Keycloak sets them up.

## 4. Give the settings to Chalker

| Variable | Value |
| --- | --- |
| `Chalker__Auth__Authority` | `https://auth.hoareau-marion.eu/realms/<realm>` |
| `Chalker__Auth__ClientId` | `chalker` |
| `Chalker__Auth__ClientSecret` | the secret from step 1, as a Sealed Secret |
| `Chalker__Auth__GroupClaim` | `organization` |
| `Chalker__Auth__RequiredGroup` | `chalker`, the organization's alias |

## Check it

1. Sign in with a member of the organization: you land on the Chalker home page with your name.
2. Sign in with a user outside the organization: you get the "Tu n'as pas accès à Chalker" page.
3. Sign out from the profile page, then open Chalker again: Keycloak asks for your password.

If step 2 lets the user in or step 1 refuses a member, look at the ID token in the Keycloak admin console (**Clients → chalker → Client scopes → Evaluate**, generated ID token). For a member it contains:

```json
"organization": ["chalker"]
```
