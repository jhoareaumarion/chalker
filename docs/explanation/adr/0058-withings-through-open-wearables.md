# 0058. Withings is connected through Open Wearables, whose users Chalker manages

- Status: accepted by the owner, by merging its pull request; proposed on 2026-12-20
- Date: 2026-12-20
- Issues: #829, for #830, #831, #832 and #833 (epic #825)
- Amends: [0057](0057-body-measurements.md) ("height and weight only", how a received weight is recognised, and what happens to one deleted at the source)
- Builds on: [0005](0005-per-athlete-isolation.md), [0012](0012-daily-database-dump.md), [0031](0031-planned-session-reminders.md), [0043](0043-time-zone-per-athlete.md)

## Context

Chalker is to receive an athlete's weigh-ins from Withings, with their body composition (owner, 2026-12-20). #829 assumed that Chalker would talk to Withings itself.

The same day the owner deployed [Open Wearables](https://github.com/the-momentum/open-wearables) 0.11.0 in the homelab, to bring Withings and Polar together. It signs in to the providers, keeps and renews their tokens, reads the data every hour, and serves it through one REST API inside the cluster. The owner wants Chalker to manage its users, so that no athlete ever sees its portal.

What its code does was read in version 0.11.0. Nothing was tried yet with a real scale: #831 does it.

## Decision

**Chalker reads Open Wearables, never Withings.** It holds no Withings key and no Withings token. Open Wearables is an optional dependency: without `Chalker__Wearables__BaseUrl` and `Chalker__Wearables__ApiKey`, no page mentions Withings and its addresses answer 404.

**Chalker creates the user.** On the first connection it creates a user in Open Wearables and keeps its identifier in a new column, `athletes.wearables_user_id` (uuid, null, unique). It sends no name and no email. The operator can write there the identifier of a user created in the portal, so that data collected before #832 is not lost.

**Connecting.** From Profil, a POST makes Chalker ask for the address of the Withings consent page and redirect to it, with Profil as the way back. Withings returns to Open Wearables, which returns to Profil. Profil never trusts that return: it asks Open Wearables for the state of the connection.

- A refusal ends on a bare page of Open Wearables, not in Chalker. The gateway redirects that address (`/api/v1/oauth/error`) to Profil, which then shows that nothing is connected.
- `form-action` in the Content-Security-Policy must allow the Withings sign-in address.

**Reading.** A task inside the application, as for the reminders (0031), reads every 15 minutes the weigh-ins of the last 100 days of each connected athlete, and adds, corrects or ignores them. Reading the same days again costs little and changes nothing, so there is no cursor to keep, and two pods running at once do no harm. Open Wearables asks Withings every hour: a weigh-in takes up to about an hour and a quarter to appear.

- The first connection brings the last 90 days, which Open Wearables fetches by itself. Nothing older.
- One athlete's failure does not stop the others. When Open Wearables does not answer, Chalker works as usual and tries again at the next pass.
- A connection `expired` or `revoked` in Open Wearables: Profil asks to connect again.

**What is kept.** Height, weight, fat mass and muscle mass. `body_weights` gets four nullable columns, and `weight_kg` becomes nullable for a received weight that was deleted:

| Column | Rule |
| --- | --- |
| `source` varchar | null for a typed weight, `withings` for a received one |
| `source_at` timestamptz | the instant of the weigh-in; unique for an athlete and a source |
| `fat_mass_kg`, `muscle_mass_kg` numeric(5,2) | null when the scale does not give them; received only, never typed |

"One weight a day" then holds for typed weights only. The body fat percentage is worked out from the fat mass and the weight, not stored. The composition belongs to its weigh-in and goes with it. Profil shows it as a trend and says it is an estimate: a [study of three smart scales against DEXA](https://pubmed.ncbi.nlm.nih.gov/33929337/) finds the weight accurate, but not the body composition. No level, no target, no advice.

**A weigh-in is recognised by its instant**, not by the Withings identifier: Open Wearables stores that identifier but its API does not return it.

| | 0057 | Now |
| --- | --- | --- |
| A weight corrected at Withings | corrected in Chalker | the same, for a weigh-in of the last 7 days |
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

## Security and privacy

- **The API key opens the data of every user** of Open Wearables. It stays in the `secrets` SealedSecret, is never logged, and only the server uses it. The identifier of the Open Wearables user always comes from the signed-in athlete's row (0005), never from a request; isolation tests cover it.
- **An athlete's health data is now in a second database**, with its own daily dumps kept 14 days. Open Wearables stores the Withings tokens unencrypted, so they are in those dumps too. Only the operator has access, as to Chalker's database.
- **The consent link is not tied to the browser that asked for it.** It works once, for 15 minutes. An athlete who sent theirs to somebody else, who then accepted, would receive that person's weigh-ins. Chalker never shows the link, and this is accepted for a group of friends.

## Alternatives considered

- **Chalker talks to Withings itself** (the proposal of #829). It would follow deletions and uncertain weigh-ins, and keep the data in one place. But Chalker would have to keep tokens that change at each renewal, safe with two pods, and do it all again for Polar.
- **Each athlete connects in the portal of Open Wearables.** Nothing to build for the connection, but it is an administration tool in English that shows everyone's data.
- **Open Wearables calls Chalker when a weigh-in arrives.** Faster, but it needs one more server (Svix) and a public address, and a missed call would still require a regular read.
- **Chalker reads the database of Open Wearables.** It would give the Withings identifier, but its tables change before version 1.0.
- **Every past weigh-in on the first connection.** Open Wearables can fetch them on request. Not needed to follow a weight, and can be added later.

## Consequences

- #831 is mostly done: the Withings application and its keys are in Open Wearables. What remains is the API key, the two settings, the redirect of the gateway and a trial with a real scale.
- #832 and #833 get simpler: no token, no renewal, no signature. They need a stub of Open Wearables for the tests.
- Chalker depends on an application that announces breaking changes before its version 1.0. Its version is pinned, and is updated together with a check of the calls Chalker makes.
- If Open Wearables is given up, the weights received stay: only the connection has to be built again.

## Decided by the owner, by accepting this ADR

1. Withings goes through Open Wearables, and Chalker manages its users.
2. Fat mass and muscle mass are received, and shown as an estimate.
3. A weigh-in deleted at Withings has to be deleted in Chalker too.
4. After a disconnection, the measurements already received stay in Chalker.
5. The first connection brings the last 90 days.
