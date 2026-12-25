# 0069. The phone signs in to Polar and Withings through a relay that adds the secret and keeps no token

- Status: accepted by the owner on 2026-12-25
- Date: 2026-12-25
- Issues: #1126, epic #1125
- Completes [0066](0066-local-first-app.md), section 6
- Amends: [0068](0068-sign-in-from-the-app.md), decision 9 (the app also calls the servers of Polar and Withings)

## Context

The app reads Polar and Withings itself, with the athlete's own tokens (0066). Getting a token, and renewing one at Withings, needs the secret of our application, which must never be in the app. The site keeps reading both through Open Wearables ([0058](0058-withings-through-open-wearables.md), [0061](0061-polar-data-in-chalker.md)), for the athletes who stay on it.

What the brands accept, read in their documentation on 2026-12-24:

| | Polar AccessLink v3 | Withings |
| --- | --- | --- |
| Return address | Registered, several allowed | Same; `https` and no localhost, or 10 users at most (a) |
| App scheme, PKCE | Not mentioned | Not mentioned |
| `state` | Optional, returned | Required, returned |
| Code | 10 minutes. A second use deletes all the tokens issued | 30 seconds |
| Access token | "Will not expire unless explicitly revoked"; the example says about 1 year | 3 hours |
| Renewal | None described | Renewal token of 1 year, replaced each time. The old one works for 8 hours, or until the new access token is used (b) |

(a) Seen only in search extracts of the FAQ and the glossary, whose pages no longer open. (b) From the guide for Withings' partners; the general reference confirms the 8 hours only.

The prototype (#1060) showed that both sign-ins work from a phone, with localhost addresses and test applications.

## Decision

1. **Two new applications, one at Polar and one at Withings, for the app alone.** Those of Open Wearables do not change, nor their keys and return addresses, so the site keeps working.
2. **The brands return to an `https` address of Chalker**, which encrypts the code and passes it to the app by its scheme.
3. **Four addresses under `/api/v1/apps`**, and nothing in the database. The relay never stores or logs a token, a code or an answer of a brand.
4. **The tokens stay in the native code of the phone**, encrypted by a key of the Android Keystore, out of the page and out of the backups. The phone keeps the old renewal token of Withings until the new one is written.
5. **No athlete but the owner connects before the privacy page describes the relay** (#1138, or earlier in #1241). It says that the tokens pass through the relay without being kept, and that the data goes straight to the phone. The data safety form of Google Play says the same.

### The sign-in

1. The phone makes a random proof and sends its hash to the relay, as the athlete signed in to Chalker.
2. The relay keeps in memory, for 15 minutes, a random `state`, the athlete, the brand and the hash. It gives the address of the consent page, which the phone opens in the browser.
3. The brand returns to the relay, which encrypts the code together with the `state`, for 2 minutes, and redirects to `eu.hoareaumarion.chalker:/connected`.
4. The phone checks the `state`, then sends the encrypted code and the proof. The relay checks the athlete, the brand and the proof, forgets the sign-in, and only then calls the brand, once.

| A return that is | Is refused because |
| --- | --- |
| Foreign | The phone does not know its `state` |
| Replayed | The relay has forgotten the sign-in |
| A second one for the same `state` | A `state` accepts one return only; `HEAD` uses up nothing |
| Taken by another application | It has neither the proof nor the athlete's token of Chalker |

The code is encrypted because neither brand ties it to our proof. With the code itself, another member could attach it to a sign-in of their own and receive the athlete's token.

### The addresses

| Under `/api/v1/apps` | Takes | Gives |
| --- | --- | --- |
| `POST {brand}/sign-in` | the hash | the consent address, the `state` |
| `GET`, `HEAD {brand}/return` | the code or an error, the `state` | a redirect to the app, with a button if it does not open; 200 to `HEAD` |
| `POST {brand}/token` | the `state`, the encrypted code, the proof | the access token, its life, the brand's identifier of the user, the scope; for Withings, the renewal token |
| `POST withings/renewal` | the renewal token | the same |

| Status | Meaning |
| --- | --- |
| 401, 403 | The sign-in to Chalker. The app says « En pause », never « Connexion perdue » |
| 404 | This brand is not configured |
| 410 | The sign-in is unknown, used or too old |
| 422 | The brand refused the code or the token |
| 429 | Too many calls |
| 503 | The brand does not answer, or refuses our secret |

- **422 is only for an answer known to mean a refusal.** Any other is 503, and the log keeps the status number of the brand: a connection must not be declared lost on a doubt.
- Bodies of 8 KiB at most; per athlete, 10 sign-ins and 30 renewals an hour; 10 seconds for the brand to answer. The relay never tries again by itself.
- **Older versions of the app**: `/v1` only gains optional fields, and CI replays the requests of each published version. The scopes and the consent addresses come from the server.
- Registering the athlete at Polar, and withdrawing the access, need only the athlete's token: the phone calls Polar directly.

### What the relay checks, and what it never shows

- The policy of `/api` applies: a valid token, the organization ([0051](0051-access-by-keycloak-organization.md)), a known athlete. Only the return is anonymous, since a browser brings it.
- The request log leaves out the query. The HTTP client of the relay logs nothing and follows no redirect, as for Open Wearables. An error is logged with the brand, the step and the status only.
- `/api` answers `no-store`, and the service worker of the site leaves it alone.
- Bug reports from the app (#1134) leave these calls out.
- Tests use a false brand with made-up values that are easy to recognise. With the most detailed logs, none may appear in a log, an error answer or a table. A return that is foreign, replayed, expired or without the right proof causes no call to the brand.

### A renewal whose answer is lost

1. The phone makes one renewal at a time, in the background too, and keeps the old token meanwhile.
2. It writes the new tokens **before the first use** of the new access token, since that use ends the old one.
3. Without an answer, it tries again with the old token, at once and then when there is a network.
4. « Connexion perdue » shows only after a 422.

After more than 8 hours, the athlete may have to connect again. Withings keeps the weigh-ins, so none is lost.

### While the site still runs

An athlete who switches connects the phone first, then disconnects the site: Polar only gives the workouts uploaded after the registration with the new application. What arrives twice is recognised by the app (#1128, #1129).

## Alternatives considered

- **The applications of Open Wearables for both.** At Polar, disconnecting one side revokes the athlete's access, and a code used twice deletes all the tokens. Withings documents nothing on this.
- **A verified link to the app (App Link) for the return.** No other application could take it, and Google Play now gives the lasting key it needs. But a verification that fails loses the sign-in. To look at later, together with the return of 0068.
- **A proxy that adds the secret to any call.** Less code, but health data would pass through the homelab.
- **The relay keeps the last renewal for a few minutes**, in case its answer is lost. It would store tokens.
- **Polar's newer API, v4.** Its tokens last 12 hours, and its documentation of the renewal is unclear.

## Consequences

- A sign-in under way is lost when the server restarts: the athlete starts again.
- `network_security_config.xml` gains the servers of Polar and Withings that the phone reads, and the check of the APK in CI follows. The page, through a plugin, can then reach them too, without a token.
- When the sign-in to Chalker ends, Withings pauses within 3 hours. Polar goes on.
- Two more secrets in the homelab. Without them, the brand answers 404.

### Risks that remain

- A hostile application on the phone, working with a member of Chalker, that brings the athlete to agree on the real consent page. ADR 0068 accepts a similar risk.
- The code itself passes in the address of the return, so in the history of the browser, and in the log of the gateway if it keeps queries. A member who read it before it is used or expires could attach it to a sign-in of their own.

### Not verified

- Whether the gateway of the cluster logs queries. To check before the first connection.
- That two applications live side by side for one athlete. Polar describes the registration by partner, which suggests it; neither brand promises it. #1060 does not say yet whether the site still received its data the day after the prototype connected.
- Only real accounts can show: that the brands accept these return addresses, and that the redirect opens the app; that 30 seconds are enough at Withings; that the old renewal token works after a lost answer, and what Withings answers to a dead one; how long a token of Polar lasts.

## Sources

- Polar: [AccessLink v3](https://www.polar.com/accesslink-api/), [v4](https://www.polar.com/polar-api-v4/)
- Withings: [reference](https://developer.withings.com/llms.md), [OpenAPI](https://developer.withings.com/openapi.yaml), [tokens, in the guide for partners](https://developer.withings.com/developer-guide/v3/integration-guide/dropship-sdk/get-access/access-and-refresh-tokens/)
