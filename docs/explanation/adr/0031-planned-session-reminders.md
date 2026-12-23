# 0031. Planned sessions are reminded by a task inside the application

- Status: accepted by the owner on 2026-12-15; amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-13
- Issues: #249, epic #212
- Amends: in [0027](0027-push-notifications.md), "sending happens in the request"; in [0005](0005-per-athlete-isolation.md), where the current athlete comes from

## Context

The owner, 2026-12-13, wants a notification an hour before a planned session ([0029](0029-planned-sessions-and-proposed-renfo.md)), to remember it, and one an hour after, to complete it. Nothing happens in a request at those times, and the ownership filter hides every row from code without an athlete.

## Decision

**A hosted service of the application looks for due reminders every minute.** No scheduled job to deploy and no queue: one pod serves a handful of athletes. Without push keys it does nothing.

**It acts for one athlete at a time.** It reads the athletes, a shared table, then for each opens a database context whose current athlete is that one (`CurrentAthlete.For`). The ownership filter and the save check apply as in a request; nothing turns them off.

**Each reminder is marked on the session**, `reminded_before_at` and `reminded_after_at`, by one conditional update made before sending. A rolling update runs two pods for a moment, and only one of them wins the update. A change of date or time clears both marks.

**Windows.** The first reminder is due from an hour before the time of the plan until that time. The second is due from an hour after it, for 12 hours: after an outage, or for old plans left unvalidated, nothing stale arrives. The time of a plan is wall-clock time in the athlete's zone ([0018](0018-session-time-of-day.md)).

**The notification opens a page of the session**: its card in the list before, the edit page, which validates it, after. The text names no more than the time, since it shows on a locked screen.

## Alternatives considered

- **A Kubernetes CronJob running a command.** One more object to deploy and watch, for the same code.
- **A queue of notifications written when a plan is saved.** It must be kept in step with every edit and deletion; reading the plans needs nothing more.
- **A query across athletes.** It would be the first way out of the ownership filter, which [0005](0005-per-athlete-isolation.md) keeps for sharing.

## Consequences

- A reminder is sent at most once: if the push service refuses it, it is not tried again.
- A reminder can be up to a minute late.
- A plan saved less than an hour before its time is reminded at once. One saved with a past time of today gets only the second reminder.
- A device with no subscription at the time of a reminder misses it.
- The pass costs a few queries per athlete and per minute, which fits a handful of athletes only.
