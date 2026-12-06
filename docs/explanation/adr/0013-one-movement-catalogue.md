# 0013. One movement catalogue for lifts and workout movements

- Status: accepted by the owner on 2026-12-06; the session muscle rule is superseded by [0014](0014-session-muscle-load-by-part.md); the part movement rule is superseded by [0015](0015-structured-movement-lines.md); the Strength part's single lift by [0017](0017-force-part-several-lifts-and-a-cap.md)
- Date: 2026-12-05
- Issues: #25, #27, #28, #35, #36, #43, M3 stories on part movements and the session muscle map
- Extends: [0007](0007-catalogues-and-derived-state.md) (the lift catalogue becomes the movement catalogue; its seeding and PR rules are unchanged)

## Context

The owner wants the movements of a session to carry muscle groups, like the lifts of the PR board (2026-12-05):

- AMRAP, For Time and EMOM parts get an optional list of movements, chosen from a catalogue. Examples are pull-ups, burpees, wall balls and rowing.
- The session detail shows one muscle map combining every movement of the session.

So far only the Strength part (#43) refers to a catalogue entry (a lift). The lift catalogue (ADR 0007) holds barbell lifts only, and the PR screens assume that every entry is something you take a rep-max on. Its tables do not exist yet: M1 creates them (#25).

## Decision

**One catalogue, `movements`, replaces `lifts`.** A lift is a movement whose `is_lift` flag is set. The flag decides two things:

- whether the movement appears on the lift screens (#25, #35, #36);
- whether it can hold rep-max records (#28) and be the lift of a Strength part (#43).

The application enforces both. Other movements (pull-up, burpee, row…) can only be listed in a part. In the interface and the stories "lift" keeps its meaning (CLAUDE.md); "movement" is the wider word.

**Seed and in-memory catalogue as in ADR 0007, renamed.** The seed file is now `seed/movements.json`. The `migrate` step inserts the names that are missing and never updates or deletes. Each seeded movement carries its muscle ids by level, and each seeded lift also carries its family. Both are loaded into memory at startup and found by `name_key` for seeded movements only. A movement an athlete added has no family and no map. Uniqueness by normalised name covers all movements, so the same name can't be both a lift and another movement.

**Part movements are rows.** A new athlete-owned table, `part_movements`, holds the movements listed on an AMRAP, For Time or EMOM part. It stores the part, the position and the movement, and nothing else: reps, loads and distances stay in the workout description. Parts are replaced as a whole on edit (ADR 0006), and their movements with them.

**Session muscle map, derived.** A session's worked muscles are those of every movement of the session: the lifts of its Strength parts and the movements of its other parts. A muscle takes the highest level any movement gives it. Movements without levels add nothing. This is computed by a pure domain function on each view and never stored, like PR status. The map and the written list are the same partial and resources as on the lift page (#36).

## Alternatives considered

- **A separate `movements` table next to `lifts`.** This keeps the lift catalogue pure, but a session map would then read two catalogues, and "add a missing entry" would exist twice with two uniqueness rules. A Strength part would also be the one place that points to the other table.
- **Free-text movement names on the part.** No catalogue, so no muscle levels to look up.
- **Movements with reps and loads per part.** This would be structured workout entry, which the owner has not asked for. ADR 0008 keeps reps and loads in the text for the same reason.

## Consequences

- M1 builds `movements` (with `is_lift`) and `seed/movements.json` instead of `lifts` and `seed/lifts.json`. The stories' behaviour is unchanged: the lift screens list lifts only. Doing this now, before the table exists, avoids a rename migration.
- The owner signed off the seeded movements on 2026-12-06 (#60): 37 movements, none of them a lift, and 22 lifts (#25). Athletes can add a missing movement (#60), as they can a lift (#27). The UI/UX designer must give each one muscle levels, with sources, in the design system's `lifts.json` and generator. The muscle-map spec's "not in a session" no longer holds.
- `rep_max_records.movement_id` and a Strength part's `movement_id` must point to a lift. This is an application rule: a check constraint cannot look at another table. Tests cover it.
- Where ADR 0005 and ADR 0007 name the table `lifts` and the file `seed/lifts.json`, read `movements` and `seed/movements.json`; `movements` is on the shared list in place of `lifts`. The "author never shown" rule of #27 applies to every movement.
- `part_movements` is athlete-owned (ADR 0005) and its rows reference shared movements. The model test classifies it.
- The deferred paste-and-parse (ADR 0008) could later propose movements from this catalogue. Nothing here commits to it.
