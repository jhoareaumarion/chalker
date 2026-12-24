# Architecture overview

Status: designed on 2026-12-04, before any code exists. This page describes the intended architecture; each significant choice has an [ADR](adr/README.md) with the alternatives that lost. The owner accepted the ADRs on 2026-12-04, two of them with a change (.NET 11 in 0001, `IStringLocalizer` in 0009); the workout text parser (0008) is deferred. Once code exists, this page must describe what is built.

## What Chalker is

A private training log for the owner and a few friends. An athlete logs sessions made of parts (AMRAP, EMOM, For Time, Strength, Renfo, Free-form, and the rests between them) by filling in structured fields, keeps rep-max records per lift with a derived PR history, and marks gymnastics skills as achieved on a seeded tree. It is a phone-first web application in French, reachable from the internet, where nothing is visible without a Keycloak account in the right group.

The design is sized for that: one container, one database, one maintainer, no on-call. It is built on .NET 11 (ASP.NET Core and EF Core 11) and PostgreSQL 18.

This page describes the site. The local-first Android app, being built in `app/`, is described in [0066](adr/0066-local-first-app.md).

## The system in one picture

```mermaid
flowchart LR
    phone[Athlete's browser]
    kc[Keycloak<br/>auth.hoareau-marion.eu]
    subgraph cluster[k3s homelab]
        gw[Cilium gateway<br/>TLS, chalker-https listener]
        subgraph ns[namespace chalker]
            subgraph pod[chalker pod]
                init[init: migrate<br/>schema + movement seed]
                web[web :8080<br/>management :8081]
            end
            db[(PostgreSQL 18<br/>PVC)]
            files[(Encrypted backups<br/>of the app, PVC)]
        end
        kubelet[kubelet probes]
        alloy[Alloy] --> loki[Loki / Grafana]
    end
    phone -- HTTPS --> gw -- HTTP :8080 --> web
    phone -- sign-in redirect --> kc
    web -- discovery, keys, token --> kc
    init --> db
    web --> db
    web -. when configured .-> files
    kubelet -- :8081 /healthz /readyz --> web
    web -. stdout JSON .-> alloy
```

There is one deployable, the `Chalker.Web` image. It contains the whole application and runs in two modes: the web server, and `migrate`, which the pod runs first as an init container. All state is in PostgreSQL, except the encrypted backups of the Android app, files on a volume of their own. The pod itself is disposable.

## Components

| Component | Responsibility | Decided in |
| --- | --- | --- |
| `Chalker.Domain` | Entities and value types (load, duration), validation rules (which return codes, not sentences), score formatting, PR derivation, skill catalogue with states and layout. No database, no HTTP. (The workout text parser would live here; it is deferred, see [0008](adr/0008-workout-text-parsing.md).) | [0001](adr/0001-dotnet-11-and-solution-layout.md), [0007](adr/0007-catalogues-and-derived-state.md) |
| `Chalker.Web` / Pages | Razor Pages by feature area: Sessions, PRs, Lifts, Skills, Profile. Server-rendered HTML; htmx swaps fragments. | [0002](adr/0002-server-rendered-razor-pages-with-htmx.md) |
| `Chalker.Web` / Resources | The French interface text, in resource files by feature area, read through `IStringLocalizer`. Pages and code contain no sentences. | [0009](adr/0009-french-only-ui-and-fixed-locale.md) |
| `Chalker.Web` / Auth | OIDC sign-in, server-side session store, membership check, athlete provisioning, sign-out. | [0004](adr/0004-oidc-server-side-session-and-group-gate.md) |
| `Chalker.Web` / Data | One EF Core `DbContext`, the ownership filter and write interceptor, migrations, movement seeding. | [0003](adr/0003-postgresql-ef-core-and-migrations.md), [0005](adr/0005-per-athlete-isolation.md) |
| `Chalker.Web` / Security | Response headers and CSP, antiforgery, rate limiting, public-endpoint list. | [0002](adr/0002-server-rendered-razor-pages-with-htmx.md), [0004](adr/0004-oidc-server-side-session-and-group-gate.md), [0011](adr/0011-runtime-shape.md) |
| `Chalker.Web` / Operations | Health endpoints on the management port, `migrate` command, logging, configuration validation. | [0011](adr/0011-runtime-shape.md) |
| `Chalker.Web` / Operations, `BackupStore` | The encrypted backups of the app: receiving, listing, reading, deleting, and the rotation (`BackupRotation`, in the domain). The server cannot read them. | [0066](adr/0066-local-first-app.md) |
| `Chalker.Web` / Operations, `AppExport` | All the rows of one athlete as JSON, for the app that takes over from the site, with the figures to check the import ([reference](../reference/athlete-export.md)). | [0066](adr/0066-local-first-app.md) |
| `seed/` | `movements.json` and `skills.json`: the catalogue content signed off by the owner. | [0007](adr/0007-catalogues-and-derived-state.md), [0013](adr/0013-one-movement-catalogue.md) |
| PostgreSQL 18 | Domain data, sign-in sessions, data-protection keys. | [0003](adr/0003-postgresql-ef-core-and-migrations.md) |

The tables are described in the [data model reference](../reference/data-model.md), the settings in the [configuration reference](../reference/configuration.md).

## How a request is handled

1. The gateway terminates TLS and forwards to port 8080.
2. Rate limiting, then security headers, apply to everything.
3. The session cookie is resolved to a session row. No session: a page request is redirected to Keycloak, an htmx request gets 401.
4. Authorisation: unless the endpoint is on the public list, the session must belong to an athlete (a member of the Keycloak organization, [0051](adr/0051-access-by-keycloak-organization.md)). Otherwise: the 403 page.
5. A POST must carry a valid antiforgery token, or gets 403.
6. The page handler works through the `DbContext`, whose ownership filter limits every query to the current athlete. Another athlete's resource is simply not found: 404.
7. The page renders HTML, taking every piece of text from the French resources. One JSON log line is written.

A request under `/api`, for the Android app, leaves this path after step 2: it takes an access token of Keycloak instead of the cookie, and answers in JSON ([0066](adr/0066-local-first-app.md), [reference](../reference/configuration.md)). It is off unless configured. The backups of the app do not go through the `DbContext`: each athlete has a folder, and the only one a request reaches is that of the athlete of its token.

### Reachable without signing in

On port 8080: the OIDC callback paths (`/signin-oidc`, `/signout-callback-oidc`), static assets (`/css/...` and `/assets/...`: stylesheets, scripts, icons, fonts, with no user data), the error pages, the page that follows a reset (`/profile/reset/done`), the offline page (`/offline`) and the privacy page (`/privacy`): rendered pages with fixed text and no data. Nothing else. `/healthz` and `/readyz` exist only on port 8081, which the Service does not expose.

## The main flows

**Sign-in.** Any page without a session redirects to Keycloak (authorisation code with PKCE). On return, the ID token is validated, the membership claim is checked, the athlete is created or refreshed by issuer and `sub`, and a 24-hour session row is written. The browser holds only an opaque cookie. Sign-out deletes the row and ends the Keycloak session.

**Logging a session.** The session form is one HTML form holding the session and all its parts. Structural actions (add, remove or move a part, change its type, add a set) post the form and get it back re-rendered; nothing is stored. "Save" validates every part with the domain rules and writes the session, its parts and sets in one transaction, or nothing.

**Not in v1: pasting a workout.** Every part is entered by hand in structured fields. Parsing pasted text (#45 to #47) is deferred by the owner, and the import from an image (#49) comes after it. The proposed direction is kept in [0008](adr/0008-workout-text-parsing.md): any source produces a part proposal that the athlete reviews and confirms into the same form. The database is ready for it: each part records its origin (`source_kind`: `manual`, or `image` for a part read from a whiteboard photo, ADR 0041) and has a column for the original text, so the feature can be added later without changing existing rows.

**PRs.** A record is a row: lift, reps, load, date. Nothing about PR status is stored. A lift's history lists the records for a rep count by load, heaviest first, then by date. The first is the current PR; a record that was the heaviest at its date is a past PR. The PR board, the history marks and the "new PR" message are computed from the athlete's records each time by one domain function.

**Skills.** The tree is loaded from `seed/skills.json` into memory at startup. The database stores one row per skill an athlete has started (athlete, skill key, level, date, note). States are computed per athlete from the tree and the achievements. The tree view is SVG rendered by the server from the same catalogue.

## Offline mode

The installed app works without a network ([ADR 0025](adr/0025-offline-mode.md), built in #188); what an athlete can do then is in the [how-to](../how-to/use-chalker-offline.md). Pages stay rendered by the server. The phone keeps:

| Kept | Where | Holds |
| --- | --- | --- |
| Static files | Cache `chalker-static` | stylesheets, scripts, fonts, icons |
| Page copies of one athlete | Cache `chalker-pages`, filled by the service worker from the list at `/offline/pages` | rendered pages, without antiforgery token |
| Changes not sent | IndexedDB `chalker`, store `outbox` | the posted fields, and what the list shows of them |
| The new session being typed | `localStorage` | its parts as on screen |

All are erased at sign-out. A queued post goes to the same page handler as an online one and is applied once (`applied_operations`), unless the entry changed since the form was made (`Version`). A release must still read what the previous one queued: add fields as optional.

## Deployment, upgrade and rollback

- Manifests live in `homelab-kubernetes-apps` under `apps/chalker/` and `apps/chalker/db/` (#18, #21), following that repository's conventions: Argo CD application, HTTPRoute on `ingress-gateway` with a `chalker-https` listener, cert-manager certificate, Sealed Secrets, Renovate bumping the image tag.
- The Chalker Deployment has one replica and rolls with `maxUnavailable: 0`. A new pod runs `migrate`, then starts the web container, and receives traffic only when `/readyz` passes. If `migrate` fails, the old pod keeps serving.
- The PostgreSQL Deployment uses `Recreate`.
- **Upgrade** is merging Renovate's pull request. **Rollback** is reverting it: the image goes back, the schema does not. This is safe because every migration must keep the previous release working ([0003](adr/0003-postgresql-ef-core-and-migrations.md)).
- **Backup** (#24, [0012](adr/0012-daily-database-dump.md)): a daily job dumps the database to a dedicated volume on the same NFS server, separate from the database's volume, and keeps 14 days. One dump contains everything but the encrypted backups of the Android app (#1092), when they are on: they are files on a volume, so that fourteen dumps do not each carry a copy of all of them, and a second job copies them. It covers corruption, a bad migration and accidental deletion. It does not cover the loss of the NFS server, a residual risk the owner accepts for now; an off-site copy and point-in-time recovery are out of scope for v1.

## Rules for the user interface

These follow from [0002](adr/0002-server-rendered-razor-pages-with-htmx.md) and [0009](adr/0009-french-only-ui-and-fixed-locale.md), both accepted by the owner. Mockups and pages must respect them. They say nothing about how screens look.

1. **Pages, not an app shell.** Every screen has its own URL and is a complete HTML document rendered by the server. No client-side routing and no state kept in the browser between pages. URL paths are in English (`/sessions`, `/prs`, `/lifts`, `/skills`, `/profile`), confirmed by the owner on 2026-12-04.
2. **Interactions are links and form submissions.** Anything a screen does must be achievable as a full page load or as "send a request, replace one region of the page with the HTML that comes back". No optimistic updates, no client-side lists, sorting or filtering of data that the server has not sent as HTML. The browser builds two lists only: what the phone has not yet sent, `/outbox` (#196, [0025](adr/0025-offline-mode.md)), and the lines of the session form (#198). A script may hide rows the server has already sent, as the movement picker does while the athlete types (#83, owner, 2026-12-06): the server search stays the fallback and its matching rule is the reference.
3. **Everything works without the enhancement.** htmx and the first-party scripts make things smoother (the exceptions: notifications, [0027](adr/0027-push-notifications.md), opening or saving without a network, [0025](adr/0025-offline-mode.md), and choosing a photo of the whiteboard on « Quel WOD ? », [0052](adr/0052-one-new-session-button.md), need the first-party scripts, among them the outbox `outbox.js`, and the service worker `/sw.js`); the page after a plain form submit is always correct and complete, except that parts, lifts, movement lines and sets of the session form are added, moved and removed by the script only (#198, [0025](adr/0025-offline-mode.md)). Values that the page shows as computed (the EMOM total, a score summary) are computed by the server; a script may only refresh them sooner. So is « Prévoir » on the PR board: a link to `/prs/plan`, which the script opens as an action sheet instead, and so are the tabs of « Haltéro »: links to pages, whose content the script puts in place of the current one (#991, [0063](adr/0063-tabs-for-the-pr-section.md)).
4. **Nothing inline.** No `<script>` with a body, no `onclick`-style attributes, no `<style>` blocks, no `style` attributes. Styling is by class in linked stylesheets. SVG uses presentation attributes or classes.
5. **Everything self-hosted.** No fonts, icons, scripts or stylesheets from a CDN or any other origin. No images from other origins.
6. **No JavaScript build and no CSS preprocessor.** Plain CSS files. A prebuilt stylesheet may be vendored. No component framework, no utility-class compiler.
7. **Native form controls.** Date: the native date input. Load: a text input with a decimal keypad, accepting comma or point. Durations: minutes and seconds. Choices: radio buttons, checkboxes, selects. The level of a skill is a native range input. No custom date pickers, custom sliders or script-driven comboboxes. The lift filter is a text field whose result list comes from the server.
8. **Validation is shown by the server.** After a submit, messages appear next to the fields concerned, in French. Do not design flows that depend on validating before submit.
9. **Confirmations are a step, not a script.** Deleting, removing an achievement, or marking a locked skill must work as a server-rendered confirmation. A native dialog may enhance it. A choice between several ways in is a page of links, not a dialog ([0052](adr/0052-one-new-session-button.md)); « Prévoir » on the PR board is the one action sheet, over a link to such a page (design system D53, #971). Exception: the declaration mode of the first arrival ([0044](adr/0044-skill-tree-declaration-mode.md)).
10. **The session form is one form.** Adding, removing and reordering parts, and adding or removing a set, each cause a round trip that returns the updated form, scrolled to what the button acted on (#80). A part's type is chosen with radio buttons: the fields of every type are in the page and CSS shows those of the checked type, so choosing a type is not a round trip; the server reads only the fields of the posted type (#78, owner, 2026-12-06). Parts are filled in by hand: there is no "paste workout" action in v1. Reordering is "move up" and "move down", not drag and drop.
11. **Sign-out is a button in a form**, not a link.
12. **The skill tree is a static drawing with links.** Server-rendered SVG on a grid: one node per skill, easier above harder, links as lines, each node a link to the skill page. Panning is native scrolling of its container. On a phone one skillset is drawn at a time and does not scroll sideways; the whole tree is offered on wide screens ([0023](adr/0023-skill-tree-one-family-at-a-time.md)). No zoom control, no drag, no animation. States are shown by an icon or label as well as colour. In the declaration mode of the first arrival, a node is a button that declares ([0044](adr/0044-skill-tree-declaration-mode.md)).
13. **French, with the agreed English terms.** `lang="fr"`, French date format, decimal comma, kilograms. AMRAP, EMOM, For Time, PR, 1RM, 3RM, 5RM, and lift and skill names stay as they are. French is the only language: no language switch, and no layout that depends on the browser's language.
14. **Text is content, kept apart from structure.** In the application every label, message and placeholder comes from a resource file ([0009](adr/0009-french-only-ui-and-fixed-locale.md)), so a mockup's French wording is a proposal that will be copied into those files, and may be edited there. Keep text out of images, out of CSS (`content:`) and out of scripts. A sentence with a variable part is one text with a slot, not fragments glued around a value. A text that changes with a count has a singular and a plural form; show both where it matters.
15. **360 px wide without horizontal scrolling**, the chip row and the scrolling container of the whole skill tree excepted.
16. **Icons** come from a self-hosted SVG sprite or inline SVG markup, not an icon font from elsewhere.

## Open points

The owner accepted the ADRs on 2026-12-04, and the product owner has brought the stories into line with them. That settled what earlier versions of this table listed: the public routes and the 401 for partial-page requests (#22), past PRs in a lift's history (#36), the wording of the skill-tree check and the behaviour on renaming or removing a skill (#29), the "session key" secret (#18), the same-date tie-breaker for PRs (ADR 0007), the expired-session limitation (ADR 0002), the two-release rule for destructive schema changes (ADR 0003), backups (ADR 0012).

Still open, for the product owner or the owner:

| Point | Stories | Reading taken by the design, to be confirmed |
| --- | --- | --- |
| Workout text parsing and image import are deferred, not decided. | #45 to #47, #49 | Not in v1. Direction kept in [0008](adr/0008-workout-text-parsing.md); the origin columns exist from the first migration. |

To be checked on the real system while building M0; each is recorded as "not verified" in its ADR:

| Check | Where | Why it matters |
| --- | --- | --- |
| The libraries and the base image behave on .NET 11 as described. | #6 | Nothing was compiled or run during the design ([0001](adr/0001-dotnet-11-and-solution-layout.md), [0011](adr/0011-runtime-shape.md)). |
| The gateway passes the real client address. | #22 | Otherwise all athletes share one rate-limit bucket ([0011](adr/0011-runtime-shape.md)). |
| ASP.NET Core 11's header-based cross-site protection works behind the gateway and leaves the OIDC callback alone. | #17, #22 | [0004](adr/0004-oidc-server-side-session-and-group-gate.md). |
| Keycloak's logout and group mapper behave as the how-to will describe. | #19, #20 | Written from memory of earlier Keycloak versions ([0004](adr/0004-oidc-server-side-session-and-group-gate.md)). |
| htmx and the sign-out redirect work under the strict Content-Security-Policy. | #22 | [0002](adr/0002-server-rendered-razor-pages-with-htmx.md). |

## Documentation that the implementation must add

Created with the code they describe, not before:

- Tutorial: run Chalker locally (database, a local identity provider, first sign-in). With #6 and #17.
- How-to: set up the Keycloak client and group mapper. With #17 and #19.
- How-to: write a migration (expand, then contract). With #21.
- How-to: add a movement or lift to the seed, add a skill to the tree. With #25 and #29.
- How-to: add a page with an identifier (isolation case, public list). With #22.
- How-to: add or change interface text (resource files, key names, plural forms). With #17, the first story that displays text.
- How-to, in `docs/how-to/`: restore the database from a dump, and take a dump by hand before a risky release. With #24, which is not done until the restore has been performed once into an empty environment and the page reflects what was actually done.
- Reference: keep the data model and configuration pages in step with the code.
