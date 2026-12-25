# Reading Polar and Withings in the app

What the Android app asks Polar and Withings, what it keeps of their answers, and where it goes on the next time (#1128, #1129, ADR [0069](../explanation/adr/0069-relay-for-polar-and-withings.md)). The code is `app/src/readings/`; its rules are in `app/src/rules/`. No token passes through it.

`readBrand(brand, { database, ask, zone, onReceived })` reads what is new. `ask` is the network, `askBrand` of `app/src/connections/` (#1126): a brand, a path and fields in, the status and the body out. The phone adds the access there, and registers the athlete at Polar before the first request. `ask` rejects when there is no answer. `readBrand` rejects only on an error of the phone; everything else is in `stopped`.

## The requests

| | Polar (AccessLink v3) | Withings |
| --- | --- | --- |
| In order | `/v3/users/sleep`, `/v3/users/nightly-recharge`, `/v3/exercises`, then `/v3/exercises/<id>` with `samples` and `zones` for each one that is new or corrected | `/measure` with `meastypes=1,8,76` and `category=1` |
| Pages | none | `offset`, while the answer says `more` |
| What it gives | 28 days of nights, 30 of workouts, and only the workouts received since the registration | everything |
| The next time | the same lists, compared with the archive | `lastupdate`, the `updatetime` of the first page of the last complete reading, less a second |

## What is written

- **A night**: its two answers as they came, `{ "sleep", "recharge" }`, in `wearable_records` under the day that Polar files it under, and the night drawn in `nights`, in one transaction for all of them. Both lists are needed first.
- **A workout**: the exercise as it came, without its route, and the row of `workouts`, in one transaction each.
- **A weigh-in**: the row of `body_weights`, recognised by its instant; one transaction a page. The answers of Withings are not archived, as on the site.

What is there already is not written again. A correction changes the row that is there: a workout keeps its session, a weigh-in that the athlete deleted stays deleted, and a recharge that Polar no longer gives does not take its RMSSD away. A weigh-in deleted at Withings stays (ADR [0058](../explanation/adr/0058-withings-through-open-wearables.md)).

What was copied from the site is not doubled. A night there has an identifier of Open Wearables: it is recognised by its day and its time, and stays as it is unless Polar gives other times, another RMSSD, or a value it did not have; Polar's answer then takes its place in the same row. A workout is recognised by its identifier, else by the instant it starts at.

## When it stops

| `stopped` | When |
| --- | --- |
| `null` | read to the end: `read_at` moves |
| `unanswered` | `ask` rejected; its error is in `cause` |
| `refused` | 401; at Withings also a `status` of 401, 342 or 343 |
| `partial` | 403; at Withings a `status` of 277, 2553 or 2555. The nights refused, the workouts are read all the same |
| `tooMany` | 429; at Withings a `status` of 601 |
| `unavailable` | any other answer that is no success |
| `malformed` | an answer that is not of the documented form |
| `replaced` | the logbook was erased, or another one put in place, meanwhile |

What was written before stays, `read_at` does not move, and the next reading asks again for what is missing. One item that cannot be read does not stop the others: it counts in `unread`.

## Before data is lost

`brand_readings` ([data model](data-model.md#in-the-android-app)) has the last complete reading of each brand. `readingLimit` gives the day to warn on, 21 days after it, and the day before which to read again, 28 days after it; null for Withings, which keeps everything. A reading that comes later finds which days are missing, and keeps them in the table until `missedDaysSeen`.

After each sign-in to Withings, `brandConnected` makes the next reading begin from the start. Disconnecting changes nothing in the logbook.

## Where the site differs

The site reads both brands through Open Wearables 0.11.0. The app gives the same nights, workouts and weigh-ins from the brands' own forms, but for this:

- Open Wearables leaves out the recharge of a night that has no `nightly_recharge_status`; the app takes its RMSSD when Polar gives one.
- The mean heart rate of a night is that of the samples of the sleep alone; Open Wearables may add those of the day.
- The site reads a night again for 3 days and a workout once; the app takes a correction for as long as Polar gives them.
