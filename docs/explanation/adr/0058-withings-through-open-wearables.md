# 0058. Withings is connected through Open Wearables, whose users Chalker manages

- Status: accepted by the owner on 2026-12-20, by merging its pull request; amended the same day by the owner (#831): Withings returns to Chalker, which always ends on Profil, and the height is not received; amended on 2026-12-21 by #862: Polar is connected the same way (section « Polar »); amended on 2026-12-21 by #877: the raw Polar workouts and nights are archived (section « Polar archive »); amended on 2026-12-21 by [0059](0059-weight-beside-the-prs.md): every older weigh-in Withings holds is brought in once; amended by [0062](0062-garmin-through-open-wearables.md): Garmin pushes its data to a public webhook; superseded for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-20
- Issues: #829, for #830, #831, #832 and #833 (epic #825); #861 and #862 for Polar (epic #863); #877 (epic #865)
- Amends: [0057](0057-body-measurements.md) ("height and weight only", the received height, how a received weight is recognised, and what happens to one deleted at the source)
- Builds on: [0005](0005-per-athlete-isolation.md), [0012](0012-daily-database-dump.md), [0031](0031-planned-session-reminders.md), [0043](0043-time-zone-per-athlete.md)

## Context

Chalker is to receive an athlete's weigh-ins from Withings, with their body composition (owner, 2026-12-20). #829 assumed that Chalker would talk to Withings itself.

The same day the owner deployed [Open Wearables](https://github.com/the-momentum/open-wearables) 0.11.0 in the homelab, to bring Withings and Polar together. It signs in to the providers, keeps and renews their tokens, reads the data every hour, and serves it through one REST API inside the cluster. The owner wants Chalker to manage its users, so that no athlete ever sees its portal.

What its code does was read in version 0.11.0, and the calls Chalker needs are listed in a comment of #832. Nothing was tried yet with a real scale: #831 does it.

## Decision

**Chalker reads Open Wearables, never Withings.** It holds no Withings key and no Withings token. Open Wearables is an optional dependency: without `Chalker__Wearables__BaseUrl` and `Chalker__Wearables__ApiKey`, no page mentions Withings and its addresses answer 404.

**Chalker creates the user.** On the first connection it creates a user in Open Wearables and keeps its identifier in a new column, `athletes.wearables_user_id` (uuid, null, unique). It sends no name and no email. The operator can write there the identifier of a user created in the portal, so that data collected before #832 is not lost.

**Connecting.** From Profil, a POST makes Chalker ask Open Wearables for the address of the Withings consent page and redirect to it. Withings returns to Chalker, which hands the answer over to Open Wearables and then always shows Profil, with a message: connected, refused, or failed.

- The return address registered at Withings stays the one of Open Wearables. The gateway redirects it to Chalker with its query, for `GET` only: Withings checks the address with `HEAD`, which Open Wearables answers.
- With the consent address, Open Wearables gives a single-use `state`. Chalker keeps it for 15 minutes in a protected cookie, with the athlete it belongs to. A return whose `state` is not the one of the signed-in athlete is not handed over, and connects nothing.
- Chalker hands the code over at once, since it is valid 30 seconds, through the cluster and without following the redirect it gets back. Any answer other than a success is a failure: an expired link, Withings or Open Wearables that does not answer.
- Profil does not rely on the return alone: it asks Open Wearables for the state of the connection.
- Once this redirect is in place, Withings can only be connected from Chalker, no longer from the portal. It is therefore set up with #832, after the trial of #831. Polar gets the same redirect with #862 (section « Polar »).
- `form-action` in the Content-Security-Policy must allow the Withings sign-in address.

**Reading.** A task inside the application, as for the reminders (0031), reads every 15 minutes the weigh-ins of the last 100 days of each connected athlete, and adds, corrects or ignores them. Reading the same days again costs little and changes nothing, so there is no cursor to keep, and two pods running at once do no harm. Open Wearables asks Withings every hour: a weigh-in takes up to about an hour and a quarter to appear.

- The first connection brings the last 90 days, which Open Wearables fetches by itself. Nothing older.
- One athlete's failure does not stop the others. When Open Wearables does not answer, Chalker works as usual and tries again at the next pass.
- Open Wearables says `revoked` both when the access is lost and after a disconnection on purpose. Chalker keeps the difference in `athletes.withings_connected_at` (timestamptz, null), written when the connection is made or first seen, cleared by « Déconnecter ». Written and no longer active: Profil asks to connect again.
- A lost access is noticed when Open Wearables next renews its token, so some hours later, and some errors of Withings leave the connection active. Profil then still says that it is connected; the date of the last weigh-in is what tells.

**What is kept.** Weight, fat mass and muscle mass. Not the height: Open Wearables only fetches measurements dated in the last 90 days, and most heights are older. The athlete types it in Profil or in the onboarding. `body_weights` gets four nullable columns, and `weight_kg` becomes nullable for a received weight that was deleted:

| Column | Rule |
| --- | --- |
| `source` varchar | null for a typed weight, `withings` for a received one |
| `source_at` timestamptz | the instant of the weigh-in; unique for an athlete and a source |
| `fat_mass_kg`, `muscle_mass_kg` numeric(5,2) | null when the scale does not give them; received only, never typed |

"One weight a day" then holds for typed weights only. The body fat percentage is worked out from the fat mass and the weight, not stored. The composition belongs to its weigh-in and goes with it. Profil shows it as a trend and says it is an estimate: a [study of three smart scales against DEXA](https://pubmed.ncbi.nlm.nih.gov/33929337/) finds the weight accurate, but not the body composition. No level, no target, no advice.

**A weigh-in is recognised by its instant**, not by the Withings identifier: Open Wearables stores that identifier but its API does not return it.

| | 0057 | Now |
| --- | --- | --- |
| A weight corrected at Withings | corrected in Chalker | the same, for a weigh-in of the last 7 days; if its date is changed, it arrives as a second one |
| A weight deleted at Withings | deleted in Chalker | **stays: the athlete deletes it in Chalker too** |
| A weight deleted in Chalker | does not come back | the same: its row stays, with `source_at` and without its values |
| Someone else's weigh-in on a shared scale | | received like the others: the athlete deletes it in Chalker |

Open Wearables never removes what Withings deleted, and does not look at the mark Withings puts on a weigh-in it cannot attribute with certainty.

**Disconnecting** deletes the athlete's Withings data in Open Wearables and its tokens. What Chalker received stays in Chalker. Withings has no call to withdraw an application's access: Profil says that this is done in the Withings account.

**« Réinitialiser mon compte »** deletes the user in Open Wearables, with all its data, before the rest. If Open Wearables does not answer, nothing is reset and the page says to try again, rather than leaving health data behind without a word.

**Two settings of Open Wearables change** (in `homelab-kubernetes-apps`, #831):

- `PULL_SYNC_LOOKBACK=7d`. By default it only asks for weigh-ins dated after its last read: one that the scale sends late would be lost, and a correction never seen.
- `WITHINGS_DEFAULT_SCOPE=user.info,user.metrics`. By default it also collects activity and sleep, which Chalker does not use. To confirm in #831 that the reading of weigh-ins works without them.

**No common interface for applications.** Polar is a later epic, with its own decision on what a Polar workout brings to a session. It can use the same user and the same settings.

## Polar (#862)

Polar is connected and disconnected as Withings, with the same Open Wearables user and the same settings, as foreseen. What #861 found in Open Wearables 0.11.0 changes four details, none of them in what Chalker reads, since it reads nothing from Polar yet (M38):

- **One access, not narrowed.** Polar AccessLink has a single scope, `accesslink.read_all`: Open Wearables collects workouts, sleep, nightly recharge, continuous heart rate, daily activity and cardio load. Polar gives only the workouts uploaded after the connection (within 30 days), and 28 days of sleep and nightly recharge: what is not collected from the connection on is lost, which is why Polar is connected before Chalker uses it.
- **Registered at Polar.** On the callback, Open Wearables registers the user at AccessLink. Deleting its Polar data (« Déconnecter Polar ») or the user (« Réinitialiser mon compte ») deregisters it there first, which withdraws the access. It is best effort: if Polar does not answer, Open Wearables still revokes the connection on its side. Profil therefore says that the access can be checked and withdrawn in the settings of the Polar Flow account.
- **Disconnecting deletes the collected Polar data**, as for Withings. Since #877, what Chalker archived stays (below).
- **Its own column and cookie.** `athletes.polar_connected_at` tells a lost access from a disconnection, as `withings_connected_at`. The consent cookie is one per app, with its own Data Protection purpose: a `state` given for Withings connects nothing for Polar. `form-action` also allows `https://flow.polar.com` and `https://auth.polar.com`: the first redirects to the second, and the browser checks every redirect against `form-action`.

The connection code takes the app as a parameter (`WearableApp`) rather than being copied: the two flows are the same calls with another provider name. Reading stays per app, as decided above: what a Polar workout brings to a session is the decision of M38.

## Polar archive (#877)

Amended on 2026-12-21, before M38's ADR ([#864](https://github.com/jhoareaumarion/chalker/issues/864)), at the owner's request: without it, data would be lost while M38 is decided. Polar keeps 30 days of workouts and 28 of nights; Open Wearables keeps nights and a workout's summary but drops its zones, heart rate samples and RR intervals, which only its pass-through gives within those 30 days; and « Déconnecter Polar » deletes the athlete's Polar data in Open Wearables.

So Chalker archives raw, in `wearable_records`, as they arrive: each Polar workout once, with its samples and zones and **never its route** (no GPS trace is kept); each night of the last 30 days, with the heart rate, RMSSD and breathing rate of the night, read again during its first 3 days. A task inside the application, as the Withings sync, does it every hour; one athlete's failure stops neither the others nor the application, and a first pass catches up what Polar still gives. Nothing is shown or counted from it: M38 decides. What was archived stays after « Déconnecter Polar », as the weigh-ins received from Withings; « Réinitialiser mon compte » deletes it. Profil now says so on disconnecting. No value is logged, only counts.

The table carries a provider column, so that another provider can be archived the same way; only `polar` is allowed today.

## Security and privacy

- **The API key opens the data of every user** of Open Wearables. It stays in the `secrets` SealedSecret, is never logged, and only the server uses it. The identifier of the Open Wearables user always comes from the signed-in athlete's row (0005), never from a request; isolation tests cover it.
- **An athlete's health data is now in a second database**, with its own daily dumps kept 14 days. Open Wearables stores the Withings tokens unencrypted, so they are in those dumps too. Only the operator has access, as to Chalker's database.
- **The consent is tied to the athlete who asked for it**, by the cookie above: somebody else who accepts a link sent to them connects nothing. The code and the `state` are never logged.

## Alternatives considered

- **Chalker talks to Withings itself** (the proposal of #829). It would follow deletions and uncertain weigh-ins, and keep the data in one place. But Chalker would have to keep tokens that change at each renewal, safe with two pods, and do it all again for Polar.
- **Each athlete connects in the portal of Open Wearables.** Nothing to build for the connection, but it is an administration tool in English that shows everyone's data.
- **Open Wearables calls Chalker when a weigh-in arrives.** Faster, but it needs one more server (Svix) and a public address, and a missed call would still require a regular read.
- **Withings returns to Open Wearables, which returns to Profil** (the first version of this decision). No code in Chalker, but an expired link or a failure of Withings ends on a bare technical page, and the consent is not tied to the athlete.
- **Every height ever measured, fetched once at the connection.** It would bring every old weigh-in into Open Wearables for one value that takes seconds to type.
- **Chalker reads the database of Open Wearables.** It would give the Withings identifier, but its tables change before version 1.0.
- **Every past weigh-in on the first connection.** Open Wearables can fetch them on request. Not needed to follow a weight, and can be added later.

## Consequences

- #831 is mostly done: the Withings application and its keys are in Open Wearables. What remains is the API key, the two settings and a trial with a real scale. The redirect of the gateway comes with #832.
- #832 and #833 get simpler: no token, no renewal, no signature. They need a stub of Open Wearables for the tests.
- Chalker depends on an application that announces breaking changes before its version 1.0. Its version is pinned, and is updated together with a check of the calls Chalker makes.
- If Open Wearables is given up, the weights received stay: only the connection has to be built again.

## Decided by the owner, by accepting this ADR

1. Withings goes through Open Wearables, and Chalker manages its users.
2. Fat mass and muscle mass are received, and shown as an estimate.
3. A weigh-in deleted at Withings has to be deleted in Chalker too.
4. After a disconnection, the measurements already received stay in Chalker.
5. The first connection brings the last 90 days.
6. Every return from Withings ends on Profil, with a message (2026-12-20, amendment).
7. The height is typed, never received (2026-12-20, amendment).
