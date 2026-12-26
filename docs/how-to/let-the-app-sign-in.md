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
| Valid post logout redirect URIs | Empty: the app signs out without a page |

The return address starts with the application id of the app. `eu.hoareaumarion.chalker` is final (#1034): the app keeps it for good. Enter it in full, without `*`. Why this form and not an address of the site: [ADR 0068](../explanation/adr/0068-sign-in-from-the-app.md).

« Chalker test », the APK of a pull request, is another application with another address, `eu.hoareaumarion.chalker.test:/signin`. Without it, its sign-in page says « Invalid parameter: redirect_uri ». Add it only while you try one, and remove it afterwards: anybody can build an application with that name.

Do not add this address to the client of the site, `chalker`, and do not reuse that client.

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
5. **Advanced**: leave **Always use lightweight access token** off and **Consent required** (in **Settings**) off, and set **Client Offline Session Idle** to 30 days, as long as a sign-in on the site ([ADR 0042](../explanation/adr/0042-sign-in-lasts-30-days.md)).
6. Leave **Revoke Refresh Token** (**Realm settings → Tokens**) off. It would give a new refresh token at each renewal and refuse the one before. The app keeps the new one, but a phone often loses the answer to a request: it would hold a token already refused, and the athlete, or the backup of the night, would be signed out for nothing. The setting is also that of the whole realm. What it protects against, a copied token, is met here by the key of the Android Keystore, which does not leave the phone.

## 4. Always ask for the password

Another application on the phone can use the name `chalker-app`. If the browser still has a session of Keycloak, from the site for example, it would get a lasting token without a word to the athlete. So this client does not accept such a session.

1. **Authentication → Flows → browser → Action → Duplicate**, name it `chalker app browser`.
2. In the copy, delete the step **Cookie**. Leave the others.
3. **Clients → chalker-app → Advanced → Authentication flow overrides → Browser flow**: choose `chalker app browser`.

Leave the flow `browser` of the realm as it is: the site and the other applications use it. The cost: an athlete signed in on the site types the password once more in the app. And if the browser has the session of *another* account, Keycloak says « You are already authenticated as different user »: sign out of the site in that browser, then start again.

## 5. Check a token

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

Then check step 4, in a browser on a computer:

1. Sign in on the site.
2. In the same browser, open this address, with the realm in it. The value of `code_challenge` is an example; nothing comes of it.

   ```
   https://auth.hoareau-marion.eu/realms/<realm>/protocol/openid-connect/auth?client_id=chalker-app&response_type=code&scope=openid&redirect_uri=eu.hoareaumarion.chalker:/signin&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256
   ```

Keycloak must show its sign-in page. If the browser instead says that it cannot open an address in `eu.hoareaumarion.chalker:`, or asks to open an application, step 4 is missing: Keycloak gave a code without asking for the password.

## 6. Turn the addresses on

Not before the check of step 4 is right: from here on, a token of `chalker-app` opens the whole logbook.

Set `Chalker__Api__Audience` to `chalker-api` where the other settings of the deployment are, and restart Chalker. The realm and the organization are those of the site (`Chalker__Auth__Authority`, `Chalker__Auth__GroupClaim`, `Chalker__Auth__RequiredGroup`).

Without a token, the answer goes from 404 to 401:

```sh
curl -i https://chalker.hoareau-marion.eu/api/v1/me
```

To turn them off again, remove the setting and restart.

After the first sign-in on a phone, **Users → the account → Consents** shows `chalker-app` with « Offline Token ». After « Se déconnecter » with a network, it no longer does.

## If the app is refused

| Answer | Meaning |
| --- | --- |
| 401 `invalid_token` | No token, or one that is expired, or from another realm, or without the audience of step 2. The log says which: `App token refused: SecurityTokenInvalidAudienceException`. |
| 403 `not_a_member` | The account is not in the organization, or step 3 is missing. |
| 403 `unknown_athlete` | The account is in the organization but has no athlete: they never signed in on the site, or they reset their account. They open the site once and sign in, or start a new logbook in the app. |
| 404 `not_found` | The setting is missing, or the address does not exist. |
| 503 `unavailable` | Chalker cannot reach Keycloak or its database. |
| The sign-in page says « Invalid parameter: redirect_uri » | The address of step 1 is missing or has a typing error, or the app is « Chalker test ». |
| The app says « Connexion indisponible » after the password | `offline_access` is not a scope of the client, or the account does not have the realm role `offline_access`; or the realm is not the one of the app, `ISSUER` in `app/android/app/build.gradle`. |

Someone removed from the organization is refused as soon as their access token expires (**Realm settings → Tokens → Access Token Lifespan**, 5 minutes by default) and the app asks for another.

## What a sign-out ends

« Se déconnecter » deletes the tokens of the phone at once, then asks Keycloak to end the session. That session may also be the one of the site in the browser of the phone: the next sign-in there asks for the password. Without a network the session stays at Keycloak, unused, until **Client Offline Session Idle** has passed; no phone holds its token any more. To end it sooner, or for a lost phone: **Users → the account → Consents → chalker-app → Revoke**. Signing the account out under **Sessions** is not enough: the session of the app is an offline one. Its last access token still works until its end, 5 minutes at most.

## Try it with a Keycloak of your own

« Chalker test » can sign in with other servers, on `localhost` alone, given when it is built:

```sh
./gradlew assembleDebug -PtestIssuer=http://localhost:18080/realms/demo -PtestSite=http://localhost:18081
adb reverse tcp:18080 tcp:18080 && adb reverse tcp:18081 tcp:18081
```

The client is that of steps 1 to 4, with the address of « Chalker test ».

Chalker refuses a realm in `http`, except with `Authentication__Schemes__AppToken__RequireHttpsMetadata=false`, for this trial only.
