# 0057. Height and weight: typed by hand, or received from an application

- Status: accepted by the owner on 2026-12-20, with the three points at the end; « using the weight elsewhere » decided by [0059](0059-weight-beside-the-prs.md) (2026-12-21); amended the same day by the owner (#827): height and weight are chosen on the wheel, so a typed weight has one decimal, a received one keeps two, and in the onboarding « Retirer » takes the place of an emptied field; "height and weight only", `source_id` and the weight deleted at the source amended by [0058](0058-withings-through-open-wearables.md)
- Date: 2026-12-20
- Issues: #826, for #827, #828, #836 and #829 (epic #825)
- Amends: [0044](0044-skill-tree-declaration-mode.md) (the step « Ton profil » also asks height and weight)
- Builds on: [0005](0005-per-athlete-isolation.md), [0018](0018-session-time-of-day.md), [0025](0025-offline-mode.md), [0043](0043-time-zone-per-athlete.md)

## Context

The owner wants the athlete's height and weight in Profil, typed by hand, and later received from other applications, Withings first. The manual entry ships first. What it stores must still hold once a scale sends weights by itself, several a day if the athlete weighs themselves several times.

Nothing in Chalker uses these values yet. They are health data, the first in Chalker that say something about the body rather than the training.

## Decision

**Height and weight only.** Body fat, muscle mass and the rest are neither asked nor read from an application. One of them added later is a new decision.

**The height is one value, the weight a history.** The height is a column of `athletes`, like the sex. Each weight is a dated row of a new athlete-owned table:

| Where | Column | Rule |
| --- | --- | --- |
| `athletes` | `height_cm` smallint, null | whole centimetres, 100 to 250 |
| `body_weights` | `id` uuid, `athlete_id` uuid | as every athlete-owned table |
| | `weight_kg` numeric(5,2) | 20 to 300, up to 2 decimals, comma or point |
| | `measured_on` date | not in the future, in the athlete's zone |
| | `measured_at` time, null | wall-clock time, as for a session (0018); null when not known |
| | `created_at`, `updated_at` timestamptz | |

The ranges are conventions, there to catch a typing error.

**One typed weight a day.** Typing a weight for a day that already has a typed one replaces it. A form sent twice, or the onboarding step validated again, therefore adds nothing. A weight typed for today takes the current time; one typed for a past day has none.

**The weight shown is the latest**, by date then time, whatever its source; one without a time comes before the others of its day. A typed weight and a received one of the same day are both kept.

**A received weight says where it comes from.** Two columns are added with the first application (#833), not before: `source`, null for a typed weight, and `source_id`, the identifier the application gives, unique for an athlete and a source. Weights typed before then are already right: their source is null.

| | Typed weight | Received weight |
| --- | --- | --- |
| Correct it in Chalker | yes | no: at the source, and the next sync brings the correction |
| Delete it in Chalker | yes | yes, and it does not come back |
| A sync done again | never touches it | finds it by `source_id`, adds nothing |
| Deleted at the source | | deleted in Chalker |

So that a deleted weight does not come back, its row stays with its `source_id` and without its value: what is erased is the measurement. This is the one exception to "deletes are real".

**A received height only fills an empty one.** It is read once, when the application is connected. The height of an adult does not need a sync, and what the athlete typed is never overwritten.

**What an application must give** to be added: weights in a unit that converts to kilograms, the moment of the measurement, an identifier that does not change, and a way to know what was corrected or deleted. Chalker has no common interface for applications until there is a second one. How Withings meets this is the subject of #829.

**The onboarding asks both, and requires neither.** « Ton profil » asks the sex, the height and the weight. The sex stays required; height and weight can be left empty (owner, 2026-12-20), and the page says so. A value typed there must still be valid. On coming back to the step, a field then emptied removes the height, or the weight typed that day.

**Privacy.**

- Only the athlete sees their measurements: the ownership filter of 0005, and isolation tests.
- No value is written in a log, an error message sent elsewhere or a bug report.
- « Réinitialiser mon compte » deletes them, and its question names them.
- They are in the daily dumps, kept 14 days (0012), so a deleted measurement disappears from there within 14 days. They are not encrypted apart from the rest: the keys would be in the same database and the same dump.

**Online only.** Profil is not available offline (0025), and this does not change it. A weight can wait for the network, and can be typed for a past day.

## Alternatives considered

- **Only the current weight, on `athletes`.** Enough for a profile line, but a scale sends a series, and a history cannot be rebuilt later from values that were overwritten.
- **One table for every kind of measurement** (`kind`, `value`, `unit`). Ready for body fat or a waist size that nobody asked for, and it loses the column types and ranges that the database checks.
- **A history of the height.** It would hold one row for almost everyone.
- **A typed weight always wins over a received one.** A weight typed once would hide every weigh-in that follows.
- **Received weights that cannot be deleted in Chalker.** Simpler, with no row to keep, but a weigh-in of someone else on a shared scale would stay until it is corrected in the other application.
- **`source` and `source_id` from the first story.** Two columns that stay empty until #833, and for good if Withings is given up.
- **Height and weight required in the onboarding.** Nothing needs them, and an athlete may not want to give them.

## Consequences

- #828 ships without knowing anything of Withings; #833 adds two nullable columns, makes `weight_kg` nullable for the deleted received weights, and converts no data.
- The reset must delete `body_weights` explicitly: rows do not go with the athlete.
- An athlete who wants to correct a received weight has to open the other application.
- Using the weight elsewhere (loads relative to bodyweight, strength ratios) is a later decision. It will have to say which weight applies to a past session, which the history allows.

## Decided by the owner (2026-12-20)

1. Only height and weight; no body fat.
2. Every weight is kept, not only the latest.
3. A received weight can be deleted in Chalker, but not corrected.
