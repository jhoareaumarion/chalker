# 0022. The warm-up flag is behind a switch, off by default

- Status: superseded by [0028](0028-warm-up-for-strength-and-renfo.md); accepted by the owner on 2026-12-13
- Date: 2026-12-13
- Issues: #148
- Amends: [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md) part B ("Warm-up is excluded")

## Context

ADR 0020 let an athlete mark a part, a Force set or a set of a movement line as warm-up, so that it counts nothing in the muscle map. The owner, 2026-12-13: remove the notion for now, but keep a setting to bring it back later.

## Decision

**One setting, `Chalker__Features__Warmup`, `false` by default.** Read once at startup with the other settings. A value other than `true` or `false` stops the process.

| | On | Off (default) |
| --- | --- | --- |
| Session form | "Échauffement" on a part, "Éch." on each set | nothing; a flag already saved rides along as a hidden field |
| Session page and list | "(éch.)" after a set, "· échauffement" after a part type | nothing; flagged and unflagged identical sets group together |
| Muscle map | flagged work counts nothing | every set counts |

**The data stays.** The `is_warmup` columns and their check are kept. A session saved and edited while the feature is off keeps its flags, so turning the feature back on shows them as they were.

## Alternatives considered

- **Remove the feature and drop the columns.** The owner preferred being able to bring it back.
- **Hide the controls only.** Flags saved before would still change the map and the set texts without any way to see or clear them.
- **A setting per athlete.** Nothing else is per athlete, and the feature is off for everyone.

## Consequences

- The warm-up code and its tests stay. The tests turn the feature on where they need it.
- With the feature off, sessions flagged before the change count in full in the muscle map.
