# 0073. In the app, the reps of a movement without a load follow the athlete's best

- Status: accepted by the owner on 2026-12-26, the figures of section 2 included; section 2, after the first time, is amended by [0075](0075-progression-of-a-renfo.md)
- Date: 2026-12-26
- Issues: #1351, #1352, #1353, epic #1349
- Amends: [0035](0035-types-of-renfo.md), « the prescription of a movement », for the app only
- Builds on: [0029](0029-planned-sessions-and-proposed-renfo.md), [0066](0066-local-first-app.md)

## Context

A movement that cannot take the strength prescription takes the base one: 4 sets of 12 to 15 reps at 65 % of the 1RM (0035). For a movement without a load there is no 1RM: nothing sets how hard the set is, and 12 to 15 reps are asked of everyone. Pike push-up is proposed so for the skill Pike push-up, whose goal is 10 reps, to an athlete whose best is 3.

The app already knows how to answer: the practice of a skill in transfer takes half of the athlete's best. That best is not used for the movements that support a skill.

Pike push-up and Box pike push-up are also in their own `supportedBy`. In transfer, the skill opens the Renfo as its practice, then comes back at 12 to 15 reps.

The site is frozen: what follows is for the app only.

## Decision

### 1. Which movements

A movement in the base prescription that has no load in the catalogue (neither a lift, nor done with a barbell, a dumbbell or a kettlebell), is not held, and is the movement of a skill whose goal is in reps, or in reps of each leg. Pike push-up, Push-up, Ring row and Wall walk are; Dead bug and Glute bridge are not, and keep 12 to 15 reps, as nothing is known of them.

### 2. The reps

The **best** is the larger of the level reached on the skill and the most reps done in one working set of the movement, in the Renfo parts of the plans that the loads are read from (the last 30).

| Best | Reps filled in | Target |
| --- | --- | --- |
| None | 1 | 1 to 3 |
| 1 to 11 | half of the best, rounded up | from that half to the best, or to 2 for a best of 1 |
| 12 or more | 12 | 12 to 15, as today |

With a best of 3: 2 reps, target 2 to 3. With 10: 5 reps, target 5 to 10. Half of the best is the dose of a practice in transfer (0035); it is rounded up here, as four sets of one rep are little work for a best of 3.

The level of a skill stops at its goal. Reading the sets done lets the reps go on rising above it, and up to 12 without the athlete marking anything.

### 3. Sets, rest and supersets do not change

The movement keeps the base prescription: 4 sets, 1 min 30 of rest, and the same pairs. Only the reps of its line differ, so the choice of movements, the length of the session and the limits of 0035 are untouched. The text of the part gives its target by name, beside that of the movement it is paired with.

### 4. A practice is not proposed twice

The movement of a practice is taken off the supports of every chosen skill. The place it leaves goes to the next support, by the rules of 0035.

## Consequences

- Nothing is stored and there is no migration. The reps planned are read as before: only movements with a load have a next load, and this rule leaves those alone.
- The app and the site differ. The rules that the comparison covers take the difference as a parameter, so that every case stays compared at the rule of the site; tests of the app cover its own.
- An athlete who has not marked their level gets few reps at first, then more from what they do.

## Alternatives considered

- **A fourth prescription, with its own sets and rest** (5 sets, 2 min). Closer to strength work, but a superset needs two movements of one prescription: the movement would always be alone, and take one of the three parts.
- **An easier regression in place of the movement.** It is what transfer is for, when no rep is done.
- **An added load**, such as a vest, once the reps are high: not asked for.
- **The level alone.** It stops at the goal, 3 for a Wall walk, and asks the athlete to mark it.
