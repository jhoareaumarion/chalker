# 0043. Each athlete chooses their time zone

- Status: accepted by the owner on 2026-12-15, recording what #124 built
- Date: 2026-12-15
- Issues: #124
- Supersedes: in [0009](0009-french-only-ui-and-fixed-locale.md), "the same zone for every athlete"; in [0018](0018-session-time-of-day.md), "the rest of ADR 0009 stands: one configured zone"

## Context

ADR 0009 computes "today" in one configured zone, `Chalker__TimeZone` (default `Europe/Paris`), for every athlete, and leaves a zone per athlete to a later story. ADR 0018 planned it as #124 and stored session times as wall-clock time so that it would change nothing already saved. #124 shipped; no ADR recorded it, only a note in the status line of 0009.

## Decision

**An athlete may choose a zone in their profile**, among the IANA zones (`athletes.time_zone`, nullable). Without one, or with one the system's time-zone data no longer knows, the configured zone applies.

**"Now" and "today" are those of the signed-in athlete's zone**, read once a request (`Clock`): the default date and time of a form, "not in the future", "today" in the fatigue and the review, and the display of timestamps stored in UTC. A task that acts for an athlete ([0031](0031-planned-session-reminders.md)) uses that athlete's zone.

**Stored dates and times are not converted.** A session keeps the wall-clock time it was entered with (0018); changing one's zone moves nothing already saved.

## Alternatives considered

- **The browser's zone, read on each request.** No setting to choose, but a script for every page that needs "today", and a phone abroad changes what "today" means without the athlete asking.

## Consequences

- Two athletes may see a different "today" at the same moment; nothing compares their dates.
- An athlete who travels and changes their zone sees past sessions at the hour they were entered, not converted.
