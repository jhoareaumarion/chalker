# Configuration and runtime interface

Status: as designed on 2026-12-04. This page is the contract between the Chalker image and the manifests in `homelab-kubernetes-apps`. It must be kept in step with the code. Background: ADRs [0003](../explanation/adr/0003-postgresql-ef-core-and-migrations.md), [0004](../explanation/adr/0004-oidc-server-side-session-and-group-gate.md) and [0011](../explanation/adr/0011-runtime-shape.md).

## Image

| Item | Value |
| --- | --- |
| Registry | `ghcr.io/jhoareaumarion/chalker`, a public package (owner's decision, 2026-12-05): no pull secret in the cluster and no token for Renovate |
| Tags | For each version released by a run on `main` (ADR 0050): `X.Y.Z`, recorded as the git tag `vX.Y.Z`, and the commit SHA. A merge that needs the site (`.github/scripts/changes.py`; not the app of `app/` nor documentation alone) is a patch computed by GitVersion (a major for `!` or `BREAKING CHANGE`); a completed milestone is the next minor, from a run that `milestones.yml` dispatches, with an annotated tag naming its milestones (`Milestones: #<n> \| <title>`). Milestones closed up to the cutoff of `.github/scripts/release.py`, and those with a line `Releases: app` in their description, make no minor |
| Platform | linux/amd64 |
| Runtime | .NET 11, on the `aspnet:11.0-resolute-chiseled-extra` base image (Ubuntu 26.04, with ICU and time-zone data) |
| User | non-root (the base image's default user) |
| Writable paths | `/tmp`, and `Chalker__Backups__Path` when it is set; mount an `emptyDir` there when the root file system is read-only |

## Modes

| Arguments | Behaviour |
| --- | --- |
| none | Runs the web server. Never changes the schema. |
| `migrate` | Applies pending schema migrations, inserts missing seeded lifts, exits 0. Exits non-zero on any failure. Meant for an init container. Needs the database settings; does not need the `Auth` settings. |
| `switch list \| invite <id> \| agree <id> <date \| none> \| undo <id>` | Run by the operator in the pod: where the logbook of each athlete is, and what the operator decides about it (#1139). Exits 1 when it changed nothing, 2 when the arguments are not understood. Needs the database settings only. See [switch an athlete to the app](../how-to/switch-an-athlete-to-the-app.md). |
| `read-photo <photo> [--table]` | Run on a workstation: reads one photo of a board through the photo-reading service, and prints for each movement the name read, the name after cleaning and the movement matched, as JSON or as the table of the `board-names` issue (#492). Needs `Chalker__PhotoReading__BaseUrl` and `Chalker__PhotoReading__ApiKey`, from the environment or from user secrets; nothing else. Writes nothing to disk. See [amend the board name filter](../how-to/amend-the-board-name-filter.md). |

## Ports

| Port | Serves | Expose |
| --- | --- | --- |
| 8080 | the application | Service and HTTPRoute |
| 8081 | `/healthz`, `/readyz` | container port only, for probes; not in the Service |

## Environment variables

A missing or malformed required setting stops the process at startup with a message naming the key.

| Variable | Required | Default | Meaning |
| --- | --- | --- | --- |
| `Chalker__PublicUrl` | yes | | The URL athletes use, for example `https://chalker.hoareau-marion.eu`. Redirect URIs and cookie security are built from it. |
| `Chalker__Auth__Authority` | yes | | The OIDC issuer URL: the Keycloak realm, for example `https://auth.hoareau-marion.eu/realms/<realm>`. Must be reachable from the pod. |
| `Chalker__Auth__ClientId` | yes | | The Keycloak client identifier. |
| `Chalker__Auth__ClientSecret` | yes, secret | | The client secret. |
| `Chalker__Auth__GroupClaim` | no | `groups` | The ID-token claim that lists what the user belongs to: `groups`, or `organization` for Keycloak organizations, as deployed (ADR [0051](../explanation/adr/0051-access-by-keycloak-organization.md)). |
| `Chalker__Auth__RequiredGroup` | no | `chalker` | The value that must be present in that claim, compared exactly: a group name, or an organization's alias. |
| `Chalker__Auth__SessionLifetime` | no | `24:00:00` | Absolute lifetime of a Chalker session. |
| `Chalker__Database__Host` | yes | | PostgreSQL host name. |
| `Chalker__Database__Port` | no | `5432` | |
| `Chalker__Database__Name` | yes | | Database name. |
| `Chalker__Database__Username` | yes | | |
| `Chalker__Database__Password` | yes, secret | | |
| `Chalker__TimeZone` | no | `Europe/Paris` | IANA zone that defines "today" (date defaults and "not in the future") and in which timestamps are displayed. The default for every athlete; each can choose another one in their profile (#124). |
| `Chalker__TrustedProxies` | no | empty | Comma-separated CIDR ranges from which `X-Forwarded-For` is believed. Empty: the header is ignored and the connection's address is the client. |
| `Chalker__RateLimit__RequestsPerSecond` | no | `20` | Per client address; beyond it the answer is 429. |
| `Chalker__Features__Warmup` | no | `true` | The warm-up flag of Strength and Renfo parts (ADR [0028](../explanation/adr/0028-warm-up-for-strength-and-renfo.md)): the session form offers it, the pages show it, and flagged work counts nothing in the muscle map. `false` turns it off: flags already saved are kept but ignored. Any other value stops the process at startup. See [Turn a feature on or off](../how-to/turn-a-feature-on-or-off.md). |
| `Chalker__AndroidApp__Url` | no | empty | Where an athlete gets the Android app: the link for the testers of Google Play (#1139). Empty: the site never speaks of the app. Set: on Android only, to the athletes invited or with an agreed date, and at the first sign-in of any new member. See [Switch an athlete to the app](../how-to/switch-an-athlete-to-the-app.md). |
| `Chalker__BugReport__Token` | no, secret | empty | GitHub fine-grained token with "Issues: read and write" on the feedback repository only. Empty: no bug report page and no link to it, `POST /api/v1/reports` and `POST /api/v1/movements` answer 404, and no `data-request` issue when an athlete adds a movement (#418; ADR [0024](../explanation/adr/0024-bug-reports-as-github-issues.md)). |
| `Chalker__BugReport__Repository` | no | `jhoareaumarion/chalker-feedbacks` | Where reports become issues, as `owner/name`. Keep it private: the issues carry names, and the email addresses of those reported from the site. |
| `Chalker__Push__PublicKey` | no | empty | VAPID public key of Web Push, base64url (ADR [0027](../explanation/adr/0027-push-notifications.md)). Set both keys or neither. Neither: no page offers notifications. Neither also means no session reminder and no notification of a new PR at 19:00. See [Set up push notifications](../how-to/set-up-push-notifications.md). |
| `Chalker__Push__PrivateKey` | no, secret | empty | The private key of the same pair, base64url. |
| `Chalker__PhotoReading__BaseUrl` | no | empty | Base URL of an OpenAI-compatible service that reads a photo of the whiteboard (ADR [0041](../explanation/adr/0041-whiteboard-photo-reading.md)), for example the in-cluster address of LiteLLM. Set it with the key (next row), or neither: no photo import, « Quel WOD ? » has no photo rows and the photo handler answers 404. |
| `Chalker__PhotoReading__Enabled` | no | `true` | `false` turns the photo reading off while keeping its other settings in place (they are still read and validated): the app behaves as when they are not configured. The `read-photo` command ignores it. |
| `Chalker__PhotoReading__ApiKey` | no, secret | empty | The key of that service, a LiteLLM virtual key limited to the model below (LiteLLM's JWT authentication is an enterprise feature, so a Keycloak token cannot be used). Never logged. |
| `Chalker__PhotoReading__Model` | no | `gemini-flash` | The model name the service knows. On the cluster: `board-reader`, Mistral Medium 3.1 (ADR 0041, #507). |
| `Chalker__PhotoReading__MaxImageBytes` | no | `10485760` | Largest photo accepted (JPEG, PNG or WebP), in bytes. |
| `Chalker__PhotoReading__MaxImageSide` | no | `1600` | Longest side, in pixels, of the photo sent to the model (#491). The browser reduces the photo to it (JPEG) before sending; a photo that arrives larger is reduced the same way on the server. A smaller photo is read faster. Mistral reads at most 1540 px: set `1540` with it. |
| `Chalker__PhotoReading__ReasoningEffort` | no | `low` | The `reasoning_effort` sent with each reading, so that the model thinks as little as it accepts (#491). LiteLLM maps it for Gemini: on Gemini 3 models `minimal` and `low` set the thinking level (`minimal` is accepted by the Flash models only, `low` by all), on Gemini 2.5 `low` is a budget of 1024 tokens (`none` is 0). Set `off` to send nothing and keep the model's own default; `off` for a model that does not reason, such as Mistral Medium on the cluster. |
| `Chalker__PhotoReading__TimeoutSeconds` | no | `60` | How long the reading may take before it counts as failed. |
| `Chalker__PhotoReading__ReadsPerHour` | no | `10` | Per athlete, counted in memory (reset at a restart); beyond it the answer is the failure page. |
| `Chalker__Wearables__BaseUrl` | no | empty | Base URL of [Open Wearables](https://github.com/the-momentum/open-wearables) 0.11.0, through which Withings and Polar are connected (ADR [0058](../explanation/adr/0058-withings-through-open-wearables.md)); on the cluster its in-cluster address, `http://api.open-wearables.svc.cluster.local:8000`. Set it with the key (next row), or neither: no page mentions Withings or Polar, « Applis et appareils » is absent from Profil and the `/profile/withings/...` and `/profile/polar/...` addresses answer 404. Half a configuration stops the start. |
| `Chalker__Wearables__ApiKey` | no, secret | empty | An API key of Open Wearables, sent in the header `X-Open-Wearables-API-Key`. It opens the data of every user of Open Wearables: only the server uses it, it is never logged nor sent to the browser ([how-to](../how-to/connect-open-wearables.md)). |
| `Chalker__Wearables__GarminEnabled` | no | `false` | Offers Garmin to every athlete (ADR [0062](../explanation/adr/0062-garmin-through-open-wearables.md) section 7). Off, its tile says « Bientôt », its addresses answer 404 and the Content-Security-Policy does not name Garmin. Leave it off until Open Wearables checks the secret token of Garmin's webhook (#947), Chalker uses what Garmin sends (#950) and « Confidentialité » describes Garmin: see [Connect Chalker to Open Wearables](../how-to/connect-open-wearables.md#garmin). Turning it off again hides the connection, « Déconnecter » included, stops the reading and deletes nothing; the workouts already received are still proposed: disconnect the athletes first. |
| `Chalker__Wearables__FirstPassDelay` | no | `00:01:00` | Wait, as a time span, between the start and the first Polar archive pass; one pass every hour follows. Short, so that frequent deploys do not keep the pass from ever running. Tests lower it. |
| `Chalker__Api__Audience` | no | empty | The audience (`aud`) that the access tokens of the Android app must carry, for example `chalker-api` ([how-to](../how-to/let-the-app-sign-in.md)). Empty: every address under `/api` answers 404. It must differ from `Chalker__Auth__ClientId`, or an ID token of the site would be accepted: the process then stops at startup. The realm, the claim and the organization are those of `Chalker__Auth__*`. |
| `Chalker__Backups__Path` | no | empty | The folder where the encrypted backups of the Android app are kept (#1092, ADR [0066](../explanation/adr/0066-local-first-app.md)): the mount path of a volume of its own, absolute. Empty: `/api/v1/backups` answers 404, whatever `Chalker__Api__Audience` says; with a path and no audience, it answers 404 too. Chalker never creates the folder: when it is missing or cannot be read, these addresses answer 503 and an account cannot be reset. |
| `Chalker__Backups__MaxBytes` | no | `104857600` (100 MiB) | The largest backup accepted, counted as it is received. |
| `Chalker__Backups__MaxAthleteBytes` | no | `1048576000` (1000 MiB) | The most that the backups kept of one athlete may take together. By default ten of the largest, the most the rotation keeps, so that it is never what refuses a backup. |
| `Chalker__Apps__Polar__ClientId` | no | empty | The identifier of the application « Chalker » at Polar, through which the Android app signs in (#1126, ADR [0069](../explanation/adr/0069-relay-for-polar-and-withings.md), [how-to](../how-to/connect-the-app-to-polar-and-withings.md)). Not the application of Open Wearables, which has its own. Set it with the secret (next row), or neither: the addresses of this brand under `/api/v1/apps` answer 404. One without the other stops the start. They need `Chalker__Api__Audience` too. |
| `Chalker__Apps__Polar__ClientSecret` | no, secret | empty | Its secret. Sent to Polar's token address only, never logged. |
| `Chalker__Apps__Withings__ClientId` | no | empty | The same at Withings. |
| `Chalker__Apps__Withings__ClientSecret` | no, secret | empty | Its secret. Sent to Withings' token address only, never logged. |
| `Chalker__Apps__ReturnScheme` | no | `eu.hoareaumarion.chalker` | The app that the return page opens. The only other value accepted is `eu.hoareaumarion.chalker.test`, « Chalker test », for a trial on a workstation; anything else stops the start. |
| `Logging__LogLevel__Default` | no | `Information` | Standard ASP.NET Core logging setting. Whatever it says, the request line of ASP.NET Core itself (`Microsoft.AspNetCore.Hosting.Diagnostics`) is never written: it holds the query. Chalker's own line has the route without it. |

Nothing is read from files in the image. There is no `appsettings.Production.json` with environment-specific values.

The interface language is not a setting. The culture is fixed to `fr-FR` for text, formats and parsing; the French text is compiled into the image as resource files (ADR [0009](../explanation/adr/0009-french-only-ui-and-fixed-locale.md)). No environment variable, cookie, URL or browser header changes it.

## Endpoints

### Management port (8081)

| Path | Answer |
| --- | --- |
| `GET /healthz` | 200 while the process is running. No body content of interest, no version. |
| `GET /readyz` | 200 when the database is reachable and has no migration pending for this build; otherwise 503. Does not depend on Keycloak. |

`/metrics` is reserved on this port and not served in v1.

### Application port (8080), without a session

| Path | Purpose |
| --- | --- |
| `/signin-oidc` | OIDC redirect URI (callback from Keycloak) |
| `/signout-callback-oidc` | post-logout redirect URI |
| `/css/...`, `/assets/...` | stylesheets, scripts, icons, fonts; no user data. Laid out as in the design system, `css/` next to `assets/`, because `chalker.css` loads the font from `../assets/fonts/` |
| `/sw.js` | the service worker that shows notifications; no user data |
| `/manifest.webmanifest` | web app manifest, which lets a browser install Chalker |
| `/error/...` | error pages: rendered pages with fixed French text and no user data |
| `/profile/reset/done` | where Keycloak returns after an athlete resets their account (#554): fixed French text, no user data |
| `/privacy` | what Chalker keeps and why (#944): fixed French text, no user data, no cookie. An athlete signed in sees the same text inside the app's navigation |

`/profile/withings/return`, `/profile/polar/return` and `/profile/garmin/return`, where the app comes back with the code and the `state`, are not public: they need the session of the athlete who asked, and the protected cookie of that app, `__Host-chalker-withings`, `__Host-chalker-polar` or `__Host-chalker-garmin` (Data Protection, one purpose per app, bound to that athlete, 15 minutes, HttpOnly, Secure, SameSite=Lax) holds the `state` to compare. Neither the code nor the `state` is logged: the request line keeps the route, not the query, and the client of Open Wearables has no request logging.

Every other registered route answers a request without a session with a redirect to Keycloak, or with 401 when the request comes from htmx (header `HX-Request`).

### Application port (8080), for the Android app

Everything under `/api`, except [the return of the relay](#the-relay-for-polar-and-withings), takes an access token of Keycloak in the header `Authorization: Bearer` (ADR [0066](../explanation/adr/0066-local-first-app.md)), and only with `Chalker__Api__Audience`: without it, every address there answers 404. The session cookie does not open these addresses, and a token opens no page. Chalker checks the signature, the issuer, the expiry and the audience, then the organization, at each request; the athlete is found by issuer and `sub`. A token never creates an athlete: the site does, at the first sign-in.

| Path | Answer |
| --- | --- |
| `GET /api/v1/me` | `{"athlete":{"id":"<uuid>","displayName":"<name>"},"oldestAppVersion":"0.0.0","site":{...}}`: who is signed in, the oldest version of the app this server answers, and [where their logbook is](switch-to-the-app.md) |
| `GET /api/v1/export` | all the athlete's data, for the app that takes over from the site: [its shape](athlete-export.md) |
| `GET /api/v1/export/wearable-records?after=<uuid>` | a part of the raw archive of their watches; without `after`, the first |
| `POST /api/v1/backups` | 201 and the backup stored, as in the list. The body is the encrypted file as it is, with two headers: `Chalker-Backup-Format`, its format version, a whole number from 1, and `Chalker-Backup-Sha256`, the SHA-256 of the body in hexadecimal |
| `GET /api/v1/backups` | `{"backups":[{"id":"<uuid>","receivedAt":"<UTC time>","size":<bytes>,"format":1,"sha256":"<hex>"}]}`, the last received first |
| `GET /api/v1/backups/{id}` | the bytes sent, with the same two headers, so that the app checks what it received |
| `DELETE /api/v1/backups/{id}` | 204 |
| `POST /api/v1/switch` | 200 `{"site":{...}}`: the app becomes the logbook, and the site is read only (#1139). [Its body and its refusals](switch-to-the-app.md#the-switch-post-apiv1switch). Only with `Chalker__Backups__Path` |
| `POST /api/v1/athlete` | 200 and the body of `/me`: creates the athlete of a member who has none, [with their logbook in the app](switch-to-the-app.md#a-new-member-post-apiv1athlete) |
| `POST /api/v1/reports` | 204: the report of a bug is an issue of the feedback repository (#1134, ADR [0024](../explanation/adr/0024-bug-reports-as-github-issues.md)). [Its body](#the-report-of-a-bug-from-the-app). Only with `Chalker__BugReport__Token`; a member who has no athlete can send one too |
| `POST /api/v1/movements` | 204: the data of a movement added in the app is asked for, through a `data-request` issue of the feedback repository (#1390). [Its body](#a-movement-added-in-the-app). Only with `Chalker__BugReport__Token`; a member who has no athlete can send one too |

The four under `/api/v1/backups` exist only with `Chalker__Backups__Path`, and only ever show the athlete's own backups: another's is 404.

An error is JSON, never a redirect or a page: `{"error":"<code>"}`.

| Status | Code | Meaning |
| --- | --- | --- |
| 401 | `invalid_token` | no token, or one that is not valid |
| 403 | `not_a_member` | the account is outside the organization |
| 403 | `unknown_athlete` | a member who has no athlete: they sign in on the site once, or start a new logbook in the app. Not for a report, an added movement nor for `POST /api/v1/athlete` |
| 400 | `bad_request` | a backup without its two headers, or an `after` that is not an identifier |
| 404 | `not_found` | unknown address or method, or no backup of this athlete with this identifier |
| 410 | `no_site_logbook` | an export asked by an athlete who has no logbook on the site, or no longer ([the switch](switch-to-the-app.md)) |
| 408 | `timeout` | nothing of the body came for 30 seconds |
| 409 | `already_switched`, `site_changed`, `backup_needed` | the refusals of [the switch](switch-to-the-app.md#the-switch-post-apiv1switch) |
| 409 | `backups_full` | with this one, the athlete's backups would pass their share: they delete one first |
| 413 | `too_large` | the backup is over the limit, or the body of another request is |
| 422 | `damaged` | the bytes received are not those of the checksum, or there are none |
| 429 | `busy` | another backup of this athlete is being received, or another export of theirs is being sent: ask again later |
| 503 | `unavailable` | Keycloak, the database or the volume of the backups cannot be reached |
| 424 | `github_unavailable` | GitHub did not take the report or the movement, or cannot be reached: send it again later |
| 429 | `too_many_reports` | 5 reports, or 20 added movements, of this athlete within the last hour |
| 500 | `server_error` | anything else |

The addresses of the relay add codes of their own, [below](#the-relay-for-polar-and-withings). The rate limit is the one of the site; its 429 has no body. There is no antiforgery token here: it protects a cookie, which a browser sends by itself, and a token is not sent that way.

#### The report of a bug from the app

`POST /api/v1/reports` takes a JSON body of 64 KiB at most: `id`, a UUID made by the app for this report; `title` (100 characters) and `description` (4000), with the rules of the page `/bug-report`; `diagnosis`, optional (8000), shown in a code block; `appVersion`, `androidVersion` and `phoneModel`. The server adds the athlete's name and id, the UTC time, its own version and the trace id; no email address. A member without an athlete is named by their account at Keycloak (`sub`). Nothing of the report is logged or stored. The same `id` sent again within a day makes no second issue; the server remembers it in memory, so a restart forgets it.

#### A movement added in the app

`POST /api/v1/movements` takes a JSON body: `id`, the UUID of the movement on the phone; `name`, 2 to 60 characters; `lift`, true or false. The issue is the one of a movement added on the site: the name, lift or not, and the UTC date the server received it, with no athlete, account or phone. Nothing is stored, and the catalogue of the site does not change. The same `id` sent again within a day makes no second issue, as for a report. Twenty an hour for each athlete, apart from the reports, with the same codes.

**Which backups are kept.** After each one stored, the others go except:

- the last 7 daily ones: the newest of each of the last 7 days that have a backup;
- the last 4 weekly ones: the newest of each of the last 4 weeks that have a backup, this week included.

A day is a calendar day, from midnight to midnight, and a week goes from Monday to Sunday, both in the time zone of the athlete's profile, else `Chalker__TimeZone`, when the rotation runs. The day the clock changes is one day, of 23 or 25 hours. The time is when the server finished receiving, by its clock. « Newest » means received last, whatever that time says: when the clock was ahead for a while, the backups received since are kept as usual, and the one dated in the future takes one place among them. A backup is often both a daily and a weekly one, so there are ten at most: with one a day, the last 7 days and the last backup of the 2 or 3 weeks before. A day without a backup makes nothing go.

**When a backup is stored.** Its bytes go to a file with a temporary name. Only when they are all there, match the checksum and are on the disk does the file get its final name, and only then do older ones go. An upload that stops or is refused changes nothing.

#### The relay for Polar and Withings

The phone signs in to Polar and Withings itself; these addresses add the secret of our application, and keep neither a code nor a token (#1126, ADR [0069](../explanation/adr/0069-relay-for-polar-and-withings.md)). `{brand}` is `polar` or `withings`, in lower case. Bodies and answers are JSON, bodies of 8 KiB at most.

| Path under `/api/v1/apps` | Body | Answer |
| --- | --- | --- |
| `POST {brand}/sign-in` | `{"proofHash":"<hash>"}`: the SHA-256 of the proof, in base64url without padding (43 characters). The proof is a random text of 43 to 128 visible ASCII characters that the phone keeps, as the `code_verifier` of RFC 7636 | `{"consentUrl":"https://...","state":"<state>"}`: the page to open in the browser, scope included, and the name of this sign-in, which lasts 15 minutes |
| `GET {brand}/return` | none: `code` or `error`, and `state`, in the query, from the brand | an HTML page that opens the app (below) |
| `HEAD {brand}/return` | none | 200, and nothing is used up |
| `POST {brand}/token` | `{"state":"<state>","code":"<encrypted code>","proof":"<proof>"}` | `{"accessToken":"...","expiresIn":<seconds>,"userId":"<digits>","scope":"...","renewalToken":"..."}`. `renewalToken` for Withings only; `scope` is absent when the brand does not give it, as Polar |
| `POST withings/renewal` | `{"renewalToken":"..."}` | the same, with the next renewal token |

**The return** is the only address without a token: a browser brings it. For a sign-in under way it opens `eu.hoareaumarion.chalker:/connected` (the scheme is `Chalker__Apps__ReturnScheme`), by itself and by a button, with in the query:

- `state`, and `code`, encrypted with the `state` and good for 2 minutes;
- or `state` and `error`: `denied` when the athlete refused, `failed` for anything else. The sign-in is then over.

A `state` accepts one return. A second one, or a `state` that is unknown, of the other brand or older than 15 minutes, gets a page that opens nothing (410).

`POST {brand}/token` ends the sign-in, then asks the brand, once and for 10 seconds at most. It is never tried again: Polar deletes all the tokens of a code used twice. After an error that is not a 400 or a 413, the athlete starts again from `sign-in`, except for a 401 or a 403, which are about the sign-in to Chalker and come before anything is used.

| Status | Code | Meaning |
| --- | --- | --- |
| 400 | `bad_request` | a field that is missing or not of the form above |
| 404 | `not_found` | the brand is unknown, or has no application here |
| 410 | `sign_in_gone` | the sign-in is unknown, used, too old, of another athlete or brand, or the proof or the encrypted code is not its own. The brand was not called |
| 413 | `too_large` | a body over 8 KiB |
| 422 | `refused` | the brand is known to have refused the code: `invalid_grant` at Polar, the status 304 at Withings. Never for a renewal today: no status of Withings is known for a dead renewal token |
| 429 | `too_many_calls` | more than 10 sign-ins or 30 renewals of this athlete in an hour |
| 503 | `brand_unavailable` | the brand did not answer, answered something else, or refused our application. The log says which |

401, 403, and the 503 `unavailable` when Keycloak cannot be reached, are those above.

The sign-ins under way and the counts are in the memory of the pod: a restart ends the first and forgets the second, and the relay needs a single pod (`replicas: 1`).

**What is logged.** For a failure, a line `<Brand> <exchange or renewal> failed: <reason> (status <number>)`, the number being the HTTP status, or Withings' own status, which it gives in the body of a 200; 0 is no answer. Nothing that was sent or received is logged, at any level: the HTTP client of the relay has no logging, and the request line leaves the query out.

**What can still be seen on the way.** The brand puts the raw code in the address of the return. It is in the history of the athlete's browser, and in what the gateway records if that keeps queries. Encrypting it afterwards does not help there: a member of Chalker who read it before it is used or expires (30 seconds at Withings, 10 minutes at Polar) could bring it to the return of a sign-in of their own, and receive the athlete's token. So the gateway must not keep the query of this address ([how-to](../how-to/connect-the-app-to-polar-and-withings.md#3-keep-the-codes-out-of-the-gateway)).

## What the cluster must provide

| Need | Detail |
| --- | --- |
| PostgreSQL 18 | Reachable with the settings above. The user must be able to create tables in the database. Its volume is on the homelab's NFS storage (owner's decision; risk and mitigations in ADR 0003). |
| Keycloak client | Confidential; standard flow; PKCE S256; redirect URI `<PublicUrl>/signin-oidc`; post-logout redirect URI `<PublicUrl>/signout-callback-oidc`; the client scope `organization` as a default scope, which adds the claim to the ID token ([how-to](../how-to/set-up-keycloak-client.md)). |
| Keycloak client of the Android app | Only with `Chalker__Api__Audience`: public, PKCE S256, an audience mapper and the scope `organization` in the access token ([how-to](../how-to/let-the-app-sign-in.md)). |
| Outbound HTTPS to `api.github.com` | Only for bug reports and data requests (a movement an athlete added), when a token is set. |
| Outbound HTTP to the photo-reading service | Only when `Chalker__PhotoReading__*` is set: the LiteLLM address, from the Chalker namespace. |
| Outbound HTTP to Open Wearables | Only when `Chalker__Wearables__*` is set: its API, `api.open-wearables.svc.cluster.local:8000`, from the Chalker namespace. Calls: create a user, ask for the consent address of Withings, Polar or Garmin, hand over the code the app returned (`/api/v1/oauth/{withings|polar|garmin}/callback`, redirects not followed), read the connections of every app in one call (3-second limit: Profil opens without them), delete the data of one app (`/connections/{withings|polar|garmin}/data`) or the user (up to 2 minutes: Open Wearables calls the provider first), and, every 15 minutes from each pod, read the weigh-ins of the last 100 days of each connected athlete (`/api/v1/users/{id}/timeseries`, 30 seconds a page; #833). and, a minute after the start, then every hour, from each pod, for each athlete with Polar connected, list their Polar workouts and read each new one with its samples and zones, never its route (`/api/v1/providers/polar/users/{id}/workouts`, a pass-through to Polar's 30 days), and read their nights of the last 30 days with their heart rate, RMSSD and breathing rate (`/api/v1/users/{id}/events/sleep` and `/timeseries`; 30 seconds a call; #877) and Polar's recovery scores of those days (`/api/v1/users/{id}/health-scores?category=recovery&provider=polar`, by `limit` and `offset`; #955); in the same pass, for each athlete with Garmin connected while it is offered, their Garmin workouts of the last 30 days with their zones (`/api/v1/users/{id}/events/workouts?provider=garmin&include=zones`) and their nights with heart rate and RMSSD (#982); and, for one athlete at once (#903), the same list of their Polar workouts and each new one, and their Garmin workouts as in the hourly pass (#983), when they search their workout at the end of a run (at most once every 15 seconds) or open a done session with nothing linked (at most once every 5 minutes, per pod), the page waiting 5 seconds at most. Through Open Wearables, Chalker never calls Withings, Polar or Garmin itself. |
| Outbound HTTPS to the token addresses of Polar and Withings | Only with `Chalker__Apps__*`: `polarremote.com` and `wbsapi.withings.net`, from the relay. No data of an athlete is read there. |
| Gateway redirect for Withings, Polar and Garmin | Only with Open Wearables: the return address registered at Withings and at Polar stays the one of Open Wearables, and the gateway redirects its `GET` (not its `HEAD`) to `<PublicUrl>/profile/withings/return` or `<PublicUrl>/profile/polar/return` with the query (`homelab-kubernetes-apps`, `apps/open-wearables/route.yaml`). Without it, connecting from Profil ends on a bare page of Open Wearables. Garmin's, to `<PublicUrl>/profile/garmin/return`, comes with #947. |
| Content-Security-Policy | With Open Wearables, `form-action` also allows `https://account.withings.com`, `https://flow.polar.com` and `https://auth.polar.com` (Polar redirects from the first to the second), where « Continuer vers Withings » and « Continuer vers Polar » are redirected; with Garmin offered, `https://connect.garmin.com` and `https://sso.garmin.com` too (the consent redirects to the sign-in). |
| Outbound HTTPS to the push services | Only for notifications, when the keys are set: `fcm.googleapis.com`, `*.push.services.mozilla.com`, `*.push.apple.com`, `*.notify.windows.com`. |
| TLS and HTTP-to-HTTPS redirect | At the gateway. The application listens in plain HTTP. |
| Probes | Liveness on `8081/healthz`, readiness on `8081/readyz`. |
| Init container | The same image with the argument `migrate` and the same `Chalker__Database__*` variables. |
| Rollout | Rolling update with `maxUnavailable: 0`; `terminationGracePeriodSeconds: 30`. |
| Volume for the backups of the app | Only with `Chalker__Backups__Path`: a volume of its own, mounted there in the web container alone, writable by the user of the image, and by two pods at once during a rollout. It holds `<athlete id>/<backup id>.backup`, each file being the format version (4 bytes, big-endian), the time it was received (8 bytes, big-endian, in milliseconds since 1970, UTC), the SHA-256 (32 bytes), then the bytes received; at its root, `<id>.partial` is an upload under way, and `<athlete id>.reset` marks an account being reset, whose folder is to go. What a stopped pod left of either is dealt with a day later, at the next backup of any athlete: the folder goes if the athlete does not exist any more. A folder without a mark is never removed. The daily dump does not contain it: it needs a backup of its own (below). |
| Security context | `runAsNonRoot: true`, `readOnlyRootFilesystem: true`, no added capabilities. |

## Backup job

The daily dump (ADR [0012](../explanation/adr/0012-daily-database-dump.md)) is not a mode of the Chalker image and reads none of the `Chalker__*` variables. It needs:

| Need | Detail |
| --- | --- |
| Image | The PostgreSQL image of the database Deployment, same major version, bumped together with it. |
| Database access | Host, database name, user and password of the Chalker database, the password taken from the database's existing Sealed Secret. Read access to every table is enough. |
| Volume | A dedicated volume for dumps, separate from the database's volume, mounted by this job only. |
| Schedule and retention | Once a day; 14 days of dumps kept; old dumps removed only after a new dump has succeeded. |
| Excluded data | The rows of `auth_sessions`. |

The backups of the app are files outside the database, so the dump does not grow with them. With `Chalker__Backups__Path`, a second daily job copies the `.backup` files to another volume. A file never changes once it has this name, so a copy may be taken at any time. A backup the athlete or the rotation deleted leaves the copy 14 days later, as a deleted row leaves the dumps.

## Signals

On SIGTERM the server stops accepting connections, lets requests in flight finish, and exits within 30 seconds.

## Logs

One JSON object per line on standard output. Request lines carry the method, route template, status code, duration, the athlete's internal identifier and a trace identifier. Tokens, cookies, session identifiers and secrets are never written.
