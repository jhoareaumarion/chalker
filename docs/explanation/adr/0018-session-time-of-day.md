# 0018. A session has a time of day, as wall-clock time in the configured zone

- Status: accepted by the owner on 2026-12-07; "not in the future" does not apply to a plan ([0029](0029-planned-sessions-and-proposed-renfo.md)); the configured zone is superseded by [0043](0043-time-zone-per-athlete.md) (the athlete's zone)
- Date: 2026-12-07
- Issues: #122 (#124)
- Amended on 2026-12-13 by the owner: the session list orders by the time but no longer shows it on a card.
- Supersedes: part of [0009](0009-french-only-ui-and-fixed-locale.md) ("stored session dates remain plain dates"; "a session date has no time zone")

## Context

The owner, 2026-12-07: the session form asks for a date and an hour, not only a date (#122). Sessions saved before have no time; they take 00:00. Two sessions on the same day are then told apart and listed by time.

ADR 0009 stores a session's date as a plain `date`, with "today" computed in one configured zone (`Chalker__TimeZone`, default `Europe/Paris`) shared by every athlete. The owner keeps that default and plans a per-athlete time zone, chosen among the IANA zones, as a later story (#124). Records and skill achievements are not part of this change: they stay dates.

## Decision

**The time is a separate column.** `sessions` keeps `performed_on date` and gains `performed_at time` (hours and minutes, seconds always 0), `not null`, default `00:00`. The migration adds the column with that default, which gives every existing session 00:00, and nothing else.

**It is wall-clock time, with no zone stored.** The date and time are what the athlete entered, read in the zone that was in force for them: today the configured zone (ADR 0009); with #124, the athlete's zone. Nothing is converted on save or on display.

**"Not in the future" covers the time.** A session is refused when its date and time are later than "now" in that zone. The form pre-fills a new session with "now" in that zone, to the minute.

**Order.** The session list, and anything else that orders sessions, sorts by `performed_on` desc, `performed_at` desc, then `created_at` desc. The index (`athlete_id`, `performed_on` desc, `created_at` desc) becomes (`athlete_id`, `performed_on` desc, `performed_at` desc, `created_at` desc).

**The rest of ADR 0009 stands:** one configured zone, French formats, timestamps (`created_at`, `updated_at`) stored in UTC and shown in the configured zone.

## Alternatives considered

- **Replace `performed_on` with one `timestamptz`.** It turns a session into a UTC instant: every read and write converts through a zone, daylight-saving changes make some local times ambiguous or missing, and a later per-athlete zone would shift the time shown for sessions already saved. For a training log the athlete thinks in "Monday 18:30 at the box", which is a wall-clock time. Rejected.
- **One `timestamp` (without time zone) column in place of the two.** Same meaning as the decision, but it rewrites `performed_on` and every query, index and test that uses it as a date, for no gain: grouping by day stays simpler on a `date`.
- **A nullable time** ("no time entered"). The owner chose 00:00 for old sessions; a null would add a third case to the form, the display and the order.

## Consequences

- One migration, additive and reversible: dropping the column restores the previous shape. The daily dump (ADR 0012) needs no change.
- The session form posts one `datetime-local` value and splits it into date and time; the domain's "not in the future" check takes a date and a time. Tests cover the boundary at "now" and the 00:00 default.
- `docs/reference/data-model.md` gains `performed_at` and the new index in the pull request that builds #122.
- When #124 brings a per-athlete zone, only the source of "now" changes; stored sessions keep the wall-clock time they were entered with, which is what the athlete expects.
- Sessions entered before #122 show 00:00. That cannot be told apart from a session really done at midnight; accepted by the owner.
- ADR 0009 is marked "stored session date rule superseded by 0018".
