# 0040. The seed completes a movement an athlete added

- Status: accepted by the owner on 2026-12-15; amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-15
- Issues: #429, milestone M11 (#418, #430)
- Amends: in [0007](0007-catalogues-and-derived-state.md), "never updates"

## Context

An athlete adds a movement the catalogue lacks; it has no muscles, family, group, implements or figure, which only the seed file gives (ADR [0013](0013-one-movement-catalogue.md)). The owner wants the maintainer to complete it in the seed (#418) and the athlete to be told (#430). But `migrate` leaves a name that is already in the database as it is, and every screen ignores the seed for a movement that has an author. Adding the name to the seed therefore changed nothing.

## Decision

**A nullable `completed_at` on `movements`.** `migrate`, after inserting the missing names, sets it on every movement an athlete added whose name key is in the seed with the same lift flag. It changes nothing else: the name stays as the athlete typed it, the author stays recorded.

**A movement is seeded when it has no author or is completed** (`Movement.IsSeeded`). Every place that read the seed only for a movement without an author now reads it for a seeded one.

**A lift flag that differs is left alone, with a warning in the log of `migrate`.** Rep-max records hang on a lift, so turning one into a movement, or the reverse, is for the operator to decide.

## Alternatives considered

- **Clearing the author instead of a new column.** No migration, but the athlete who added it could no longer be told (#430), and the operator loses the trace #27 keeps.
- **Copying the seed's data into the database.** Families and muscles are read from the file at startup (ADR 0007); a copy would have to be kept in step with it.

## Consequences

- `completed_at` is set once and never cleared. Removing the name from the seed later leaves it set; the movement then has no seed data, as a seeded movement removed from the file.
- The previous release, during a rollout or after a rollback, ignores the column: the movement shows as an athlete's own again, without loss.
