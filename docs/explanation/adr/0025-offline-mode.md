# 0025. Offline mode: cached server pages, a form edited in the browser, and an outbox

- Status: accepted by the owner on 2026-12-13, first for reading offline (#190 to #194), then for writing offline (#195 to #201); the list of scripts is amended by [0032](0032-run-a-planned-session.md); its service worker is the `/sw.js` of [0027](0027-push-notifications.md), extended; amended by [0054](0054-correct-a-session-step-by-step.md) on 2026-12-20 (a correction of a session has a draft); superseded for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-13
- Issues: #189, epic #188
- Supersedes: in [0002](0002-server-rendered-razor-pages-with-htmx.md), "no offline mode", the server round trips that restructure the session form, the single first-party script and "no JSON API"; in [0004](0004-oidc-server-side-session-and-group-gate.md), "the back button after sign-out shows nothing" as a property of `no-store` alone

## Context

The owner, 2026-12-13, reverses "no offline mode": the installed app must work in a gym with no network, to read, to log a session, to record a PR, to mark a skill, and to correct and delete.

What makes this hard here:

- Every screen is rendered by the server, and pages are sent `no-store`.
- Adding, moving or removing a part, a line or a set of the session form is a POST that returns the form re-rendered. Its fields are numbered, and some refer to others by number.
- A sign-in ends after a set time (24 hours by default, 30 days as deployed) and a post needs an antiforgery token, so what is typed offline may only be sendable after both have expired.
- The Content-Security-Policy allows no inline script and no `eval`.

## Decision

**Keep server-rendered pages. Add a service worker, move the editing of the session form to the browser, and queue what cannot be sent.** No framework and no JavaScript build.

**Reading.** A service worker serves `/css` and `/assets` from its cache and fetches pages from the network first. Offline, or after a few seconds without an answer, it serves the last copy. It keeps only successful pages of the signed-in athlete, never a redirect or an error. It stores them with the Cache API, which `no-store` does not restrain. So that pages never opened are there too, one new endpoint lists the pages to keep (the home, the sessions of the last 3 months and the planned ones, the PR board and each lift, the skill pages, the forms), and the script fetches them when the app is open and online.

**The session form is edited in the browser only, online and offline.** Adding, removing and moving parts, lines and sets, and picking a movement, stop being round trips. The server renders, inside `<template>` elements and with the same partials as the visible form, an empty part, line, set and lift group; the script clones them. Fields are keyed, not numbered: each collection posts `….Index` values, which ASP.NET Core model binding reads, so an item keeps its name when it moves, and sets are nested in their line, lines and lift groups in their part. The server handles only "save", with the same validation as today. `PartActions` and the `Action` field are removed. There is one implementation of each behaviour and one source of markup.

Amended while building it (#198, 2026-12-13), confirmed by the owner on 2026-12-14: the fields stay numbered, as the server already reads them, and the script numbers everything again after each change. It has to renumber the labels and ids the athlete sees anyway, and the server's binding, validation and their tests stay as they are. `PartActions` goes away in steps: parts, lifts and Strength sets first; then movement lines and the picker that adds them, copied from one line per kind of movement. Replacing a movement, drawing another one in a proposal and adding a movement to the catalogue still make the round trip, so they need the network.

**Writing.** A form that reaches the server is posted as today. It carries an operation id made by the browser. When the post cannot reach the server, or gets no answer, its fields are kept in IndexedDB (the outbox) with the address, the athlete and the date. A record, a skill achievement and a delete work the same way.

A new session (#199, amended 2026-12-14) is queued like the rest. The outbox keeps, beside its fields, the parts as they are on screen, to open it again. The same snapshot is saved in `localStorage` while the athlete types, so that closing the app loses nothing; it is erased once the session is saved or queued, and at sign-out. A movement the catalogue lacks is listed as `new:<name>` and added when the session is saved, or matched to the one of that name added in the meantime, so it enters the catalogue only with a saved session. The owner confirmed this, and the draft being taken up online too, on 2026-12-14.

**Sending.** The page script sends the outbox, oldest first, when the app opens, comes back to the foreground or reports the network back. Background Sync is not used. Before each item it reads a second new endpoint, which gives the current athlete and a fresh antiforgery token, then posts the stored fields to the same page handler as an online submit, marked as a replay.

| Answer | What happens to the item |
| --- | --- |
| applied, or already applied | removed |
| 401 (session expired) | kept; the athlete is asked to sign in |
| another athlete is signed in | kept and hidden until its owner signs in again |
| refused by validation | kept with the messages; opening it shows the server's form, filled in |
| conflict | kept; the athlete chooses |
| 429, 5xx, no answer | kept; tried again later |

**Exactly once.** A new table `applied_operations` (athlete, operation id, date), athlete-owned (ADR 0005), is written in the same transaction as the change. A known id is answered as a success and changes nothing. Deleting what no longer exists is a success. Rows are kept: an outbox can be old, and the volume is tiny.

**Conflicts.** Edit and delete forms carry the `updated_at` they were made from. If the row has another one, nothing is written and the answer is a conflict. This also protects two online edits.

As built (#200, 2026-12-14): the forms carry it as `Version`; a form without one is applied. Online, the page is shown again with what is saved and what was typed; saving again keeps the latter. In the outbox the athlete keeps theirs, drops it, or, when the entry was deleted, makes it again. The pages that correct or delete an entry are copied to the phone for the sessions of the last 3 months, every record and every achievement, and fetched again only when the entry or the release changes.

**New releases.** The browser installs a changed service worker but lets it take over only when the app is next started, so an open form is not disturbed. The outbox is separate from the caches and survives. A queued post must stay readable by the next release: fields are added as optional, and a renamed field is still accepted for one release.

**Data on the phone.** Cached pages and the outbox are not encrypted by Chalker: the phone's lock protects them. No cookie and no token is stored. Signing out warns if the outbox is not empty, then erases the caches and the outbox. Sign-out needs the network. Chalker asks for persistent storage.

**What stays unavailable offline.** Proposing a Renfo session (ADR 0029), which the server computes. Signing in and out, the profile, bug reports, adding a lift from the lift screens. Values the server derives (muscle map, PR message and history marks, skill levels) do not include what is still in the outbox; a waiting entry is listed as such, with a plain summary.

## Assumptions, confirmed by the owner on 2026-12-13

| | Assumption |
| --- | --- |
| A1 | Only the installed app on the athlete's own phone is targeted; Android first, iOS not verified. |
| A2 | Data on the phone stays readable after the sign-in has expired; sending needs a new sign-in. |
| A3 | Signing out erases everything kept on the phone, after a warning. |
| A4 | A conflict overwrites nothing: the athlete chooses. |
| A5 | No encryption by Chalker. |
| A6 | Derived values may be missing until an entry is sent. |
| A7 | The session form may require JavaScript. Today it works without it (rule 3 of the architecture overview). |

A7 is new in this ADR and is its main price.

## Alternatives considered

- **Keep the server round trips online and imitate them in JavaScript offline.** The form still works without JavaScript. But every structural action, and every later change to the form, is written twice, in C# and in the script, and the offline copy is the one rarely used.
- **Screens rendered in the browser from a JSON API, with a local database.** The best offline behaviour: pending entries look like any other. It rewrites every screen, needs an API to secure, and repeats the domain rules (PRs, skill states, muscle load) in JavaScript. Too large for a handful of athletes.
- **Blazor WebAssembly.** Keeps the domain rules in C#, but still rewrites every screen, adds a download of several megabytes and needs `wasm-unsafe-eval` in the Content-Security-Policy (already rejected in 0002).
- **Sending from the service worker with Background Sync.** Sends with the app closed, where the browser supports it. It cannot be relied on, and a page script is needed anyway to sign in again.

## Consequences

- Once accepted, rules 1 to 3 and 10 of the architecture overview change: state is kept in the browser, and the session form depends on the script.
- About 200 lines of `PartActions` and their round trips go away; the script, about 400 lines today, grows substantially. A service worker and a second script file join the list of allowed scripts.
- Integration tests that drive the form through `Action` posts move to browser tests (#190), which become a required layer.
- The form's model keeps its shape: the script numbers the fields (see the amendment to the decision above), so no refactoring of `SessionForm.cs` was needed first.
- Pages of one athlete stay on the phone until sign-out. `no-store` no longer means that nothing remains on the device.

## Verified by prototype

A throwaway Razor Pages app with Chalker's Content-Security-Policy, driven by Playwright 1.66 in headless Chromium:

- a `no-store` page is cached by the service worker and reloads offline;
- offline, a part and its line are added and the part moved from cloned templates; the nested `….Index` fields bind on the server in the order shown;
- the form is saved offline to IndexedDB and survives a reload;
- with the sign-in expired, the replay gets 401 and keeps the item; after signing in it is applied;
- when the server applies a post but the answer is lost, sending again creates nothing more;
- no Content-Security-Policy violation was reported.

The prototype kept operation ids in memory and checked neither a database transaction nor conflicts.

## Not verified

- Nothing was run on Android, in Chrome or in an installed app. The service worker's life, storage eviction and the reconnect event must be checked on the owner's phone (#201).
- iOS.
- How long a page takes to give up on a weak network before showing its copy.
