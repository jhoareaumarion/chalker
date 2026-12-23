# 0002. Server-rendered Razor Pages with htmx as enhancement

- Status: accepted by the owner on 2026-12-04; "no offline mode", the server round trips of the session form, the single script and "no JSON API" superseded by [0025](0025-offline-mode.md); the one script is split into one file per feature (2026-12-13, at the owner's request), still classic scripts without a build; the service worker `/sw.js` of [0027](0027-push-notifications.md) and `run.js` of [0032](0032-run-a-planned-session.md) join them; superseded for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-04
- Issues: #2, #22, #26, #38, #41, #45

## Context

Chalker is a phone-first web app made mostly of forms, used in a gym on a mobile connection, by a handful of people. What the UI approach must make possible:

- A session form with 1 to 10 parts that can be added, removed, reordered and retyped, and Strength parts with up to 20 sets (#38, #43).
- Later, a paste, review, confirm step inside that form (#45; deferred by the owner, not in v1, see ADR 0008).
- A skill tree drawn as nodes and links (#41).
- A Content-Security-Policy without inline scripts (#22).
- An automated test that enumerates every route (#22).
- No offline mode and no native app (owner's decision).

## Decision

**Server-rendered HTML with ASP.NET Core Razor Pages.** Every screen has a URL and is a complete page. Every change of state is an HTML form POST.

**htmx 2.x as progressive enhancement.** htmx replaces a region of the page with HTML returned by the server, so that adding a part or a set does not reload the page and lose the scroll position. It is vendored as one static file under `wwwroot`; there is no CDN, no npm and no JavaScript build. It is configured with `allowEval: false` and `includeIndicatorStyles: false` so that it needs neither `unsafe-eval` nor inline styles.

**At most one small first-party script file** for conveniences that must feel instant (for example the EMOM total duration while typing). The server render is always correct without it.

**Plain CSS**, served as static files, with no preprocessor or utility-class compiler. A prebuilt stylesheet may be vendored.

**The session form is one form and the server keeps no draft.** Add part, remove part, move part, change type and add set are POSTs that carry the whole form and return it re-rendered. The deferred paste-and-review step would work the same way. Nothing is stored until "Save", which validates every part and writes the session in one transaction.

**The skill tree is SVG rendered by the server.** Nodes are links to the skill page. Positions come from the skill catalogue (ADR 0007). Panning is the native scrolling of the container. No graph library.

**Content-Security-Policy:** `default-src 'self'`, `script-src 'self'`, `style-src 'self'`, `object-src 'none'`, `base-uri 'self'`, `frame-ancestors 'none'`, and `form-action 'self'` plus the Keycloak origin. Pages contain no `<script>` body, no event-handler attribute, no `<style>` block and no `style` attribute.

**An htmx request from a signed-out browser gets 401**, not a redirect, because a fragment request cannot follow a redirect to Keycloak. The first-party script reloads the page on 401, which starts the normal sign-in.

htmx version checked on 2026-12-04: 2.0.11 is `latest` on npm; 4.0.2 is published under the `next` tag and is not used.

## Alternatives considered

- **Blazor Server (interactive).** Rich forms in C#, but every user holds a WebSocket and server-side UI state. A phone that locks its screen mid-WOD drops the circuit; a redeploy of the single replica discards every form being filled. The failure modes land exactly where Chalker is used.
- **Blazor WebAssembly, or a JavaScript SPA with a JSON API.** Two applications to build and secure, an API surface to protect, a multi-megabyte download or a Node toolchain, and `wasm-unsafe-eval` in the CSP for WebAssembly. Nothing in the backlog needs client-side state.
- **Blazor static server-side rendering (Razor components without interactivity).** The closest alternative and a viable one. Rejected because forms holding collections that change size are less well trodden there than in Razor Pages, and because it invites turning on interactive modes later, which would bring back the first two alternatives by increments.
- **Razor Pages with no JavaScript at all.** Meets every criterion, but each "Add part" reloads the page and jumps to the top on a phone. The design keeps this as the fallback behaviour and adds htmx on top.
- **A client-side graph library for the tree.** A new dependency and a script-driven layout for 27 nodes that change only by pull request; several such libraries inject inline styles, which the CSP forbids.

## Consequences

- There is no JSON API. A native client or third-party integration would need one built; none is planned.
- Every interaction costs a round trip. On a slow connection, adding a part takes as long as the network does. Accepted: there is no offline mode by decision.
- A session that expires while a form is open loses what was typed when the form is posted (the POST is answered by a sign-in). Accepted for a 24-hour session and short forms.
- The CSP constrains the mockups and every future page: see "Rules for the user interface" in the architecture overview.
- `form-action` must include the Keycloak origin, because Chromium applies `form-action` to the redirect that follows the sign-out POST. The value is derived from the configured authority.
- Pages contain no text of their own: every label and message comes from resource files through the localiser (ADR 0009). Decimal input needs care: see the same ADR.
- The route-enumeration test is straightforward, because every page and handler is an endpoint in the ASP.NET Core endpoint data source.

## Not verified

- htmx's behaviour under this exact CSP, and Chromium's handling of `form-action` on redirects, are stated from documentation and experience, not from a prototype. The browser tests (ADR 0010) fail on any CSP violation and will catch a mistake here in M0.
