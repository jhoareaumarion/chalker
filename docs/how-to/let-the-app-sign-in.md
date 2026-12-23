# Let the Android app sign in

The app of [ADR 0066](../explanation/adr/0066-local-first-app.md) calls Chalker under `/api` with an access token of Keycloak. This page creates the Keycloak client the app signs in with, then turns these addresses on. Until then they answer 404, and the site does not depend on them.

This is done once by the operator, in the realm the site uses, after [Set up the Keycloak client](set-up-keycloak-client.md). The labels are those of the Keycloak 26.8 console.

## 1. Create the client

**Clients → Create client**

| Setting | Value |
| --- | --- |
| Client type | OpenID Connect |
| Client ID | `chalker-app` |
| Client authentication | Off: a public client, since an app cannot keep a secret |
| Authentication flow | Standard flow only |
| Require PKCE | On |
| PKCE Method | `S256` |
| Root URL, Home URL, Web origins | Empty |
| Valid redirect URIs | `eu.hoareaumarion.chalker:/signin` |
| Valid post logout redirect URIs | `eu.hoareaumarion.chalker:/signout` |

The return addresses start with the application id of the app. `eu.hoareaumarion.chalker` is the id proposed in #1034: if another one is chosen, use it here. Enter each address in full, without `*`: it is what keeps the sign-in from being sent to another app.

Do not add these addresses to the client of the site, `chalker`, and do not reuse that client.

## 2. Put the audience in the access token

Chalker accepts only a token made for it. Without this step, every token is refused.

**Clients → chalker-app → Client scopes → chalker-app-dedicated → Configure a new mapper → Audience**

| Setting | Value |
| --- | --- |
| Name | `chalker-api` |
| Included Client Audience | Empty |
| Included Custom Audience | `chalker-api` |
| Add to ID token | Off, so that an ID token never opens `/api` |
| Add to access token | On |

`chalker-api` is a name, not a client to create. Do not add this mapper to a scope shared with other clients: their tokens would open `/api` too.

## 3. Put the organization in the access token

1. **Clients → chalker-app → Client scopes**: set `organization` to **Default**. Add it if it is not in the list.
2. **Client scopes → organization → Mappers → Organization Membership**: check that **Add to access token** is on. Leave the organization's id and attributes off: Chalker reads a list of aliases.
3. Keep the scope `basic` as a default scope: it adds `sub`, by which Chalker finds the athlete.
4. Keep `offline_access` as an **Optional** scope: the app asks for it, so that a backup does not need a new sign-in.
5. **Advanced**: leave **Always use lightweight access token** off, and set **Client Offline Session Idle** to 30 days, as long as a sign-in on the site ([ADR 0042](../explanation/adr/0042-sign-in-lasts-30-days.md)).

## 4. Check a token

**Clients → chalker-app → Client scopes → Evaluate**: choose a member of the organization, then **Generated access token**. It contains at least:

```json
{
  "iss": "https://auth.hoareau-marion.eu/realms/<realm>",
  "sub": "<the account's identifier>",
  "aud": "chalker-api",
  "organization": ["chalker"]
}
```

`aud` may be a list that contains `chalker-api`. **Generated ID token** must not contain `chalker-api`. For a user outside the organization, the access token has no `organization`.

## 5. Turn the addresses on

Set `Chalker__Api__Audience` to `chalker-api` where the other settings of the deployment are, and restart Chalker. The realm and the organization are those of the site (`Chalker__Auth__Authority`, `Chalker__Auth__GroupClaim`, `Chalker__Auth__RequiredGroup`).

Without a token, the answer goes from 404 to 401:

```sh
curl -i https://chalker.hoareau-marion.eu/api/v1/me
```

To turn them off again, remove the setting and restart.

## If the app is refused

| Answer | Meaning |
| --- | --- |
| 401 `invalid_token` | No token, or one that is expired, or from another realm, or without the audience of step 2. The log says which: `App token refused: SecurityTokenInvalidAudienceException`. |
| 403 `not_a_member` | The account is not in the organization, or step 3 is missing. |
| 403 `unknown_athlete` | The account is in the organization but has no athlete: they never signed in on the site, or they reset their account. They open the site once and sign in. |
| 404 `not_found` | The setting is missing, or the address does not exist. |
| 503 `unavailable` | Chalker cannot reach Keycloak or its database. |

Someone removed from the organization is refused as soon as their access token expires (**Realm settings → Tokens → Access Token Lifespan**, 5 minutes by default) and the app asks for another.
