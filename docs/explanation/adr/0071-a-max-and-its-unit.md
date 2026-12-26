# 0071. In the app, a max is kept with its unit, on the line of the movement

- Status: accepted by the owner on 2026-12-26
- Date: 2026-12-26
- Issues: #1288, epic #1287
- Amends: [0053](0053-wod-libre-step-by-step.md), « Max reps needs no column », for the app only
- Builds on: [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md), [0060](0060-prs-from-wod-and-renfo-lines.md), [0066](0066-local-first-app.md)

## Context

« Max reps » is offered for one case: a movement counted in reps, alone in the rounds of an AMRAP. It is not stored. It is told from a line without reps or quantity, and its score is a number of reps (0053). So a max of calories cannot be told from one of metres, an EMOM cannot say that a movement is in max, and a set of a Renfo must have its reps.

The site is frozen: what follows is for the app only.

## Decision

### 1. The unit of the max is kept on the line

`part_movements` gains `max_unit`: null, `reps`, `cal` or `m`. Null means that nothing is asked in max. All the sets of a line of a WOD have the same one; in a Renfo each set has its own. A rest has none.

- A migration of the app adds the column and fills nothing in.
- A line of an AMRAP that 0053 reads as max reps, and that has no `max_unit`, still reads as max reps. Sessions already logged, and those still copied from the site, need no change.

### 2. Where the result is

| Part | Asked | Result |
| --- | --- | --- |
| AMRAP, a movement alone in the rounds | reps, calories or metres | the score, in `extra_reps` with 0 rounds, as today; `max_unit` gives its unit |
| EMOM | reps or calories, for each movement that is in max | one total for the whole EMOM, reps and calories together, as today (0053); what was done of each movement is not kept |
| Renfo, a set | reps | the reps of the set |

A line in max of a WOD has therefore no amount: neither reps, calories nor metres. Its load stays, as on any line. In a Renfo, the reps of a set in max are **what was done**, never what was asked; without them nothing was said yet: a plan, or a set saved without its reps.

### 3. What reads it

- **« Refaire » and a plan** keep `max_unit`, and leave out the score and the reps done.
- **Muscle load** (0020): a WOD counts by its duration, so a max changes nothing there. A line in max of a WOD has no reps, so its effort factor is that of a line without reps. A set of a Renfo in max counts with its reps, and as a set without reps when it has none.
- **Estimated 1RM and PRs** (0060): a set of a Renfo in max counts as any other. A line in max of an AMRAP or an EMOM has no reps to count.
- **Benchmarks**: a part with a max is no attempt of one.

### 4. Movements counted in metres

Run is counted in metres already. These movements can be counted in reps or in metres, and then have a max of metres too: the farmer carries, the handstand walk, and the walking, front rack and overhead lunges. Reps stay the first choice for the lunges, metres become it for the others (owner, 2026-12-26). The load is asked beside the metres, or beside a max of metres, as it is beside the reps. The list is in the app: the seed file refuses a key that the site does not know, and the site does not change.

Nothing is stored for this: a line has had a quantity in metres since 0015, beside its load in kg. The muscle load does not change, as it counts by the duration.

## Consequences

- One nullable column. A backup made before restores; a phone that has the new version cannot give its data back to an older one, as with every migration.
- The app and the site now differ. A max of calories exists in the app only, and nothing goes from the app to the site.
- The rule in the C# does not change, so the comparison cases stay as they are. The cases of a max with a unit are tests of the app alone.

## Alternatives considered

- **Quantities of 0 for a max** (« 0 cal »): no column, but every rule that reads a quantity would have to know that 0 is not an amount, and the database refuses it.
- **The unit on the part**: enough for the AMRAP, not for an EMOM whose movements differ, nor for the sets of a Renfo.
- **Counting the result in the muscle load** (0055): that decision is still proposed, for every WOD. Should it be accepted, the score of an AMRAP and its unit are there to be read; an EMOM has its total only.
- **One result for each movement of an EMOM**, their sum making the total: it keeps what was done of each, but takes more fields to fill. The owner chose one total (2026-12-26).
- **One result for each interval of an EMOM**: more exact, and the way to log 5 × 3 min of running. It needs a table and many fields to fill after a WOD. Left for when it is asked for.
- **A max held for a time, or a max among other movements of a round**: left out, not asked for.
