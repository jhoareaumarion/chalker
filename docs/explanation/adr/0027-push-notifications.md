# 0027. Push notifications: standard Web Push sent by the application

- Status: accepted by the owner on 2026-12-13; "sending happens in the request" is amended by [0031](0031-planned-session-reminders.md) (reminders sent by a hosted service); amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-13
- Issues: #213, epic #212
- Amends: in [0002](0002-server-rendered-razor-pages-with-htmx.md), "at most one small first-party script file"

## Context

The owner, 2026-12-13, wants Chalker to send push notifications, and sets offline mode ([0025](0025-offline-mode.md)) aside for now. Which events notify an athlete is not decided, so this ADR covers the base: turning notifications on for a device, and sending one.

A notification that arrives with the app closed needs a service worker, the browser's push service and a key pair that identifies the server. Chalker can already be installed. Its Content-Security-Policy `default-src 'self'` allows a service worker of the same origin.

## Decision

**Standard Web Push with VAPID keys, sent by Chalker itself.** No third-party notification service and no account to create. The library is `Lib.Net.Http.WebPush`, unless it proves not to work on .NET 11.

**One service worker, `/sw.js`**, at the root so that its scope is the whole application. It handles `push` and `notificationclick` and caches nothing. It is served without a session, like the other static files, with `no-cache`. Offline mode, if built, extends this file and does not add a second worker.

**Turning on is a form POST.** The first-party script asks for permission when the athlete presses the button on the profile page, subscribes, and posts the endpoint and its two keys with an antiforgery token. There is no JSON API. Without a script or without push support the page offers nothing to press.

**One table, `push_subscriptions`**, athlete-owned ([0005](0005-per-athlete-isolation.md)): athlete, endpoint, `p256dh`, `auth`, creation date. One row per device. A row is deleted when the athlete turns notifications off or signs out on that device, or when the push service answers 404 or 410. Turning on first drops the browser's previous subscription, so a device that changed hands stops receiving its former athlete's notifications.

**The server posts only to known push services.** The endpoint comes from the browser, so it is untrusted: it must be an HTTPS address of Google's, Mozilla's, Apple's or Microsoft's push service. Anything else is refused when it is saved. Redirects are not followed.

**Sending happens in the request, for now.** The only notification is a test that the athlete sends to their own devices, which needs no background worker and no way past the ownership filter. The first notification that another event triggers decides that, in its own change.

**The keys are configuration.** `Chalker__Push__PublicKey` and `Chalker__Push__PrivateKey`, the latter a Sealed Secret; the VAPID subject is `Chalker__PublicUrl`. Without them there is no notification feature, as for bug reports ([0024](0024-bug-reports-as-github-issues.md)).

**Notification text is French and comes from the resource files** ([0009](0009-french-only-ui-and-fixed-locale.md)). It is composed by the server and carried in the encrypted payload; the service worker holds no text. It can be read on a locked screen, so it carries no more than that allows.

## Alternatives considered

- **Firebase Cloud Messaging or OneSignal.** A client SDK from another origin, which the Content-Security-Policy and the self-hosting rule forbid, and athletes' devices registered with one more company.
- **A self-hosted ntfy.** Athletes would install a second app, and Chalker's icon would not be on the notification.
- **Notifying only while a page is open** (server-sent events). No keys and no service worker, but nothing arrives with the app closed, which is the point.
- **Building the offline service worker first.** It is larger and independent; push does not need it.

## Consequences

- Rule 3 of the architecture overview and the security test that lists the scripts allow `sw.js`; the test changes with the file.
- Turning notifications on requires JavaScript.
- The pod needs outbound HTTPS to the push services. Notifications therefore depend on the internet, and on those companies, which see when a device is notified but not the content.
- Changing the key pair invalidates every subscription: each athlete turns notifications on again.
- A sign-in that expires removes nothing: a device keeps receiving its athlete's notifications until they are turned off or the athlete signs out.

## Not verified

- Nothing was prototyped.
- `Lib.Net.Http.WebPush` on .NET 11.
- Brave: it may need its setting for Google's push service turned on. To be checked on the owner's phone (#217).
- iOS, where only an app added to the Home Screen can receive push (iOS 16.4 or later).
- The exact host names of the four push services.
