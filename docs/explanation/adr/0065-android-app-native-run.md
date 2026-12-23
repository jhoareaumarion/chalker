# 0065. An Android app: the run of a session is native, everything else is the site in a Trusted Web Activity

- Status: proposed on 2026-12-23; to be reviewed with the owner, and confirmed on the owner's phone and in Brave (#1035)
- Date: 2026-12-23
- Issues: #1036, for #1039 to #1050 (epic #1033)
- Would amend: [0002](0002-server-rendered-razor-pages-with-htmx.md) (no native app, no JSON API); [0004](0004-oidc-server-side-session-and-group-gate.md) (a second way to sign in); [0010](0010-testing-strategy.md) (Android tests); [0032](0032-run-a-planned-session.md) (a second run, and « a native app » no longer out of proportion); [0050](0050-milestone-versions.md) (the app's own versions). Their status lines change when this one is accepted
- Builds on: [0005](0005-per-athlete-isolation.md), [0025](0025-offline-mode.md), [0027](0027-push-notifications.md), [0051](0051-access-by-keycloak-organization.md), [0061](0061-polar-data-in-chalker.md)

## Context

The owner wants the current step and its timer in a notification that stays during a session, and an alert at the end of a rest with the phone locked (2026-12-23). A web page cannot do it: Android slows it down then freezes it in the background, and the web has no notification with a live countdown. Rewriting the 80 pages of the site was considered and dropped: it brings little outside the run, and an athlete on an iPhone still needs the site.

**What the prototype showed** (#1035, emulator, Android 16, Chrome 133):

| Way to end a rest, phone asleep, no network | Result |
| --- | --- |
| Exact alarm, app killed, 10 minutes | 133 ms late |
| Alarm without the « exact alarm » permission, app killed, deep sleep | not fired 20 s after the end |
| Foreground service, without that permission, deep sleep | on time |

- The countdown is drawn by Android. The progress bar only moves when the app updates it.
- « Pause » works on a lock screen protected by a code.
- A link of the page opens the native screen, and « back » returns to the page.
- The page looks the same to the site in the app and in the PWA: the app has to say it is there.
- Keycloak being on another domain, its page shows an address bar.

**Not tried yet**: Brave, the owner's phone, music playing, the sign-in, the offline pages and the push notifications of the site inside the app, a promoted notification (Live Update).

## Decision

### 1. One app, two parts

**The run is native, in Kotlin with Jetpack Compose. Every other screen is the site, in a Trusted Web Activity** (`android-browser-helper`). The PWA stays complete, with its own run, for iPhones and computers.

- **Browser**: Chrome when it is installed, else another browser that announces Trusted Web Activities, else an ordinary tab with an address bar. The run works in the three cases.
- **Android 10 or later.** Before Android 16 the notification is an ordinary one, with the same content.
- **Code** in `android/`, in this repository: the app and the API change together.

### 2. From the site to the run, and back

- **The app opens the site with `?app=<version>`**, which the script keeps in `sessionStorage`: that tab alone is in the app, not the browser's other tabs, which share the rest of the storage.
- **`/sessions/{id}/run` stays the page that prepares the session.** In the app, « Commencer » is a link to the native run, with the session, the adjustment of the nights, the bar and the athlete.
- **The link is not trusted**: any page can open it. It only names a session, which the app reads from the API or from what it keeps, for its own athlete. Another athlete than the app's leads to the screen « Deux comptes différents » (#1038).
- **A session the app cannot run yet opens the web run**, so the native run can ship by kinds of part (#1045, #1048, #1049).

### 3. The timer

**A foreground service runs from the start of a timer to its end**, of type `specialUse`, with a wake lock. It ends the timer and moves the bar. No exact alarm: its permission is refused by default and is given in a settings screen, or is reserved by Google Play for alarm and calendar apps.

The end of a timer is kept as a time, as in `run.js`: nothing is counted, and a service stopped and started again finds the right time.

*Risk*: some makers stop services to save the battery. To be checked on the owner's phone, with rests of 1 min 30, 3 and 10 minutes. If it fails there, the exact alarm is added beside the service, with its permission asked in the app.

### 4. An API for the run, and nothing else

`/api/v1` in the same deployable, minimal API endpoints, JSON:

| | |
| --- | --- |
| `GET /me` | the athlete, and the oldest app version the server accepts |
| `GET /runs`, `GET /runs/{sessionId}` | the sessions to run, with every figure the run needs |
| `POST /runs/{sessionId}` | what was done |

- **The server computes, the app shows.** What `RunModel` works out moves to a class the page and the API share. The app holds no training rule.
- **Recorded once**: the operation id of the outbox (0025), sent again after a lost answer.
- **The contract only grows** within `v1`: a field is added, never removed or given another meaning. The app sends its version; one too old gets its own answer, and its runs stay on the phone.

### 5. Signing in

- **A public Keycloak client, `chalker-android`**, authorization code with PKCE S256, through the browser. The site's session cannot be read by the app, but an open Keycloak session should spare the password.
- **`offline_access`**, so that an athlete does not sign in again before each session: an ordinary refresh token ends with the Keycloak session. Its lifetime is set in Keycloak to 30 days without use, near the 30 days of the site (0042).
- **`/api` takes access tokens only**: issuer, signature, expiry, and an audience of its own, `chalker-api`, added by a mapper of that client. The cookie does not open `/api`, a token does not open a page. CSRF does not apply, since a browser never sends a token by itself.
- **The same gate and the same filter**: the organization (0051), read at each token, then the athlete by issuer and `sub`, then the ownership filter (0005). An athlete who never opened the site is refused: the site creates the account.

### 6. What the phone keeps

The sessions to run, the run in progress and the runs to send, in the app's private storage, by athlete, and out of Android's backups. The tokens are encrypted with a key of the Android Keystore. No token and no session goes to the logs.

- **Runs to send** go with WorkManager when a network is back, the app closed or not.
- **Signing out**: in the app, « Se déconnecter » first opens a native screen, which warns when a run waits, then erases the tokens and the sessions to run. The page then signs out as today. A waiting run stays until its athlete signs in again.

### 7. Two runs, one behaviour

**Scenarios in shared data files** (#1044): a session as the API gives it, timed actions, what is shown and sent. `run.js` passes them in the browser tests, the app in unit tests without an emulator. A change to the run changes its scenarios and both runs, in one pull request.

### 8. Versions and publication

- **The app has one number, N**: its version code, its version name and its tag `android-vN`. `changes.py` and `release.py` read `vX.Y.Z` tags only, so they ignore it; GitVersion is to be checked in #1039.
- **`changes.py` tells the two apart**: a change to `android/` alone builds no site, a change to the site alone builds no app, and one to the scenarios tests both.
- **CI publishes to the internal testing track** of Google Play, from `main`. The upload key and the Play account are secrets of a GitHub environment limited to `main`: the repository is public.
- **Milestones do not change**: closing one makes a minor version of the site, one about Android alone included. Its title on « Nouveautés » then tells the athletes about the app.

## Alternatives considered

- **Everything native.** 80 screens and some 130 reads and actions to redo, then two interfaces to maintain, for forms and lists the web does well.
- **A WebView inside the app.** It depends on no browser and could share the site's session. But web push does not work there as it does in a browser, so the notifications would go through Firebase, and offline and sign-in would have to be proven again. It is the fallback if Brave or the owner's phone fails #1035.
- **Capacitor**, for Android and iOS. Made for an interface shipped in the app, where Chalker's comes from the server. The notification would still be written in Kotlin and in Swift.
- **A push from the server at the end of a rest**, in the PWA. Needs the network, arrives late at times, and shows no countdown.
- **Another repository.** The API, `run.js`, the scenarios and the app would change in two pull requests.

## Consequences

- A new kind of step costs two implementations. This is the price of the notification without leaving the iPhone.
- The site gains a JSON API, small but to be kept compatible with the apps installed.
- Someone who does not install the app loses nothing.
- Google Play asks to declare the service; internal testing may not ask it, and its answer is not known yet.
- A lost upload key can be replaced by Google, since Play signs the app.

## To settle in the review

1. **The Keycloak page with its address bar**: left as it is (proposed), or hidden by an `assetlinks.json` served by Keycloak too.
2. **Splitting the milestone** after #1046: the app is then useful for Renfo and simple Force, and WODs, failures and sending without a network follow. Proposed: no split, since nobody but the owner has the app before #1050.
