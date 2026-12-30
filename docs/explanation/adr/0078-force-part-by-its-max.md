# 0078. In the app, a Force part is entered by its max, with the loads the athlete remembers

- Status: accepted by the owner on 2026-12-30, with the [mockup](../../ui-design/mockups/force-max-charges.html) (#1386)
- Date: 2026-12-30
- Issues: #1387
- Amends: [0017](0017-force-part-several-lifts-and-a-cap.md), the load of a set and the time of a Force part, and [0053](0053-wod-libre-step-by-step.md), the page of the sets, for the app only
- Builds on: [0066](0066-local-first-app.md)

## Context

The entry in steps asks for the sets of a lift by a % of the 1RM, with one load for all of them. A box often writes « 8 × 1 deadlift, 1:30 de repos »: the loads go up as the athlete feels, and the board gives the rest, not a duration. After the session the athlete knows their max, and some of the loads before it.

Every set had to have a load, and every Force part a duration.

The site is frozen: what follows is for the app only.

## Decision

1. **A set may have no load.** It is done: it counts in the sets and in the muscles, as a set without a known effort. It makes no PR, has no effort, no point on a curve and no part in the score. It is never estimated from the sets around it.
2. **The max has a place of its own**, « à la série », the last set at first. A load typed on a set never changes another one; a set heavier than the max takes its place. The other loads are optional, with buttons for the next load on the bar: +2,5, +5 and +10 kg.
3. **The % of the 1RM stays**, as the other way to give the loads, for a lift that has a 1RM.
4. **A part is timed by its duration or by the rest between its sets**, 0:05 to 30:00. With the rest, the duration is estimated: the rests, and 45 s a set. It is stored in `cap_seconds`, so that whatever reads a duration still finds one, and is said with « ≈ ».
5. **« Faire la séance » plays that rest** after each set but the last, before any rest the app works out.
6. **Sets that follow one another with the same reps, % and warm-up mark are one line**: « 8 × 1, max 140 kg », then each load in order. A failed set is never the max.

## Consequences

- `strength_sets.load_kg` may be null and `session_parts.set_rest_seconds` is new: migration 011 makes the table of the sets again. A copy from the site has every load and no rest.
- A session where only the max is known is a true record of that max, and says nothing else.
- The volume in kg of such a session is under what was lifted. No page of the app shows one.
- The comparison with the site keeps its cases: sets with different loads stay apart there (`asSite`), and a blank load is still refused unless the entry says that it may be blank.

## Alternatives considered

- **Loads estimated between those that are known.** They would look like loads that were lifted, on the curves and in the efforts.
- **A set without a load left out.** « 8 × 1 » would become « 3 × 1 ».
- **The max as a field of the part.** It would repeat a load of a set, and the PRs, the efforts and the curves read the sets.
- **A null duration for a part timed by its rests.** Everything that adds durations up would have to know about it.
