# The connections of the app to Polar and Withings

Facts about how the Android app holds and uses its accesses (#1126, ADR [0069](../explanation/adr/0069-relay-for-polar-and-withings.md)). `BrandAccess.java` decides, `Connections.java` opens the page of a brand and answers `src/connections/`, `RenewalWorker.java` runs with the app closed. What is done with the data read is not here.

## What is on the phone

| File in `no_backup` | Holds |
| --- | --- |
| `chalker-polar`, `chalker-withings` | the access token, the renewal token (Withings), the brand's identifier of the user, the end of the access, and the marks « registered », « paused », « lost » |
| `chalker-connecting` | while the page of a brand is open: the brand, the `state` and the proof |

Each is encrypted by its own key of the Android Keystore, and is in no backup. No token is given to the page, a log or an error.

| When | The accesses |
| --- | --- |
| « Effacer mes données » | forgotten once the data is erased, with the sign-in to Chalker; Polar is told in the background. When the phone cannot forget one, the erasing says that the phone is still connected, and can be tried again |
| A logbook is restored, or brought from the site | stay as they are, like the sign-in to Chalker. A new phone has none |
| Signing out of Chalker | stay. Withings pauses at the end of its access, 3 hours at most |

## The states

| State | When |
| --- | --- |
| `none` | never connected, disconnected, or Android lost the key |
| `connected` | |
| `paused` | Withings: the renewal needs the sign-in to Chalker, which has ended or is refused (403). Ends at the first reading after a sign-in |
| `lost` | Withings: the relay answered 422 to a renewal; the tokens are deleted. Polar: it answered 401; the token is kept, and a later reading that works ends the state |

**`lost` cannot come for Withings yet.** The relay answers 422 to a renewal only for an answer of Withings known to mean a refusal, and no status is known for a dead renewal token. Until it has been seen and added to `RelayClient.Renew`, such an access stays `connected`, and its readings fail with `unavailable`.

## Connecting

`connect` ends with `connected`, `left` (the page was closed), `denied` (at the brand), `offline`, `signed-out`, `not-member`, `unknown-athlete`, or `unavailable` for all the rest, a return too late included. A return with another `state` is ignored. If Android stopped the app behind the page, the end comes in `interrupted`.

In a browser without Auth Tab, Chrome may first ask « Continue to Chalker? » when the page of the brand took long and nothing was pressed on it. The button of the relay's page works too.

The return `<application id>:/connected` shares its scheme with the sign-in to Chalker, `<application id>:/signin`: the path says whose it is.

The app registers the athlete at Polar at once (`POST /v3/users`, with a random `member-id`), or before the next reading if that failed.

## Reading

`askBrand` allows these addresses and fields, and no other:

| Brand | Address | Fields |
| --- | --- | --- |
| Polar | `GET /v3/exercises`, `/v3/exercises/<id>` | `samples`, `zones` |
| Polar | `GET /v3/users/sleep`, `/v3/users/nightly-recharge`, both also with `/<yyyy-mm-dd>` | none |
| Withings | `POST /measure`, with `action=getmeas` | `meastypes`, `category` (1), `startdate`, `enddate`, `lastupdate`, `offset` |

It gives the status and the body, 16 MiB at most, or fails with `offline`, `unavailable`, `paused`, `lost` or `not-connected`. 403 from Polar, for the registration too: the athlete has conditions to accept there.

## Renewing the access of Withings

- When less than a minute of it is left by the clock of the phone, or when Withings refuses it (401, or the status 401 or 343 in the body), then once for that reading. That it was refused is kept, so that the work below knows it after Android has stopped the app. A wrong clock only costs a request.
- One at a time in the whole app. The others wait, then use the new one.
- The new tokens are written and read back before the new access is used. If they cannot be, they are not used, and the former ones stay.
- Without an answer, the app asks again at once with the former token. If that fails too, or for any error but a refusal, `withings-renewal`, a work of WorkManager, tries when there is a network: after 1 minute, then 6 times over about 10 hours.

## Disconnecting

The phone forgets the access first, then tells the brand: `done`, `offline`, `failed`, or `by-hand` at Withings, whose own address for it needs the secret of our application. Polar is asked to delete the registration (`DELETE /v3/users/<id>`). **On an old phone, this may end the access of the new one too**, and « Effacer mes données » does the same: a registration is that of the athlete, not of the phone. Not confirmed with a real account.

## Trying it with stubs

`./gradlew assembleDebug -PtestIssuer=... -PtestSite=... -PtestPolar=http://localhost:<port> -PtestWithings=http://localhost:<port>`, as in [Let the Android app sign in](../how-to/let-the-app-sign-in.md).
