# 0039. The muscle review: a priority from the volume and the fatigue of each muscle

- Status: accepted by the owner on 2026-12-15: the rules on 2026-12-14, the screens when the owner validated the [mockup](../../ui-design/mockups/home-muscle-review.html) on 2026-12-15.; the tile on the home page superseded by [0064](0064-home-page-in-three-sections.md) on 2026-12-22 (a line « Muscles » in « Progression »)
- Date: 2026-12-15
- Issues: #383, #384, #385, #386, #387, #388, #400
- Amends: in [0036](0036-estimated-muscle-fatigue.md), the "Fatigue estimée" map of the home page, which moves to the detail view
- Builds on: [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md), [0036](0036-estimated-muscle-fatigue.md)

## Context

The owner wants to see at a glance which muscles to strengthen, from how fatigued each is and how much it was trained lately. The estimated fatigue (ADR 0036) says what is tired now; nothing says what was neglected. The [research](../../reference/muscle-volume.md) found no publication that combines the two per muscle into a priority, and nothing that gives a window to look back on or shows that a muscle left 3 weeks is detrained.

## Decision

The home page has a "Bilan musculaire" tile that opens a detail view. Both read only the athlete's own sessions (ADR 0005) and store nothing.

### Volume

A muscle's weekly volume is its session scores (ADR 0020, with the athlete's records as of each session's date) over the last 21 days, divided by the weeks of history. Planned sessions, warm-up work and Free-form parts count nothing.

- **Weeks of history:** the days since the athlete's first done session, today included, no less than 7 and no more than 21, divided by 7. The floor stops one session from being extrapolated.
- **Levels in the detail view:** "Aucun" (0), "Faible" (under 5), "Moyen" (5 to under 10), "Élevé" (10 or more).
- **Short history:** under 21 days it is still computed, and the views say it is provisional and over how many days.
- **No done session yet:** no review; the tile and the view say so in a sentence. Without it every muscle would read as the first priority. (Added by the author of the ADR; not in the issue.)

### Priority

One scale combines both, for each muscle:

`priority = max(0, 1 − weekly volume / 10) × max(0, 1 − fatigue / high)`

`high` is the "Élevée" threshold of the estimated fatigue (`MuscleFatigue.Thresholds.Principal`, 10 since #391), so that the priority follows that setting. From 0.6 the priority is high, from 0.3 medium, from 0.1 low; below that the muscle is not coloured. The home tile shows the three levels on a body map and writes their names. With no muscle coloured it says "Rien à signaler". It calls the result a suggestion, never a measure.

### Colours

The session, lift and fatigue maps stay orange. The priority map is blue and the volume map blue-green, in three steps from the low to the high level. Values are the core of the radial gradient, the edge being 10 % darker. Since 2026-12-20 (owner) the dark theme has the same steps as the light one, darker for more, on a light grey silhouette; before, its scale was reversed.

| Map | Light | Dark |
| --- | --- | --- |
| Priority | `#5b9cf0` `#2b6bd9` `#163a85` | `#5b9cf0` `#2b6bd9` `#163a85` |
| Volume | `#17a596` `#0e7369` `#07423c` | `#17a596` `#0e7369` `#07423c` |

Measured in OKLab ΔE×100, for normal vision and simulated protanopia, deuteranopia and tritanopia: the lowest level is at least 2.7:1 against the card, adjacent levels differ by 9 or more (8 was the target), and the lowest level from an unworked muscle by 15 or more. Each map lists its muscles by level, so colour is never the only cue. The tokens, `colour.md` with its contrast table, `muscle-map.md`, a specimen and `check.pl` are updated when it is built (#386).

### Screens

The [mockup](../../ui-design/mockups/home-muscle-review.html) shows the tile, the detail view with its two maps (volume, then the fatigue as it is today), and the states of the tile. #400 adds to the detail view, for each muscle, the sessions and movements that worked it.

### Changing a value

The 21 days, the 7-day floor, the volume levels, the divisor 10 and the priority levels are constants of one domain class, like those of `MuscleFatigue`. Changing one does not need a new ADR: an issue says what was observed, the constants and the tests change, and the [research page](../../reference/muscle-volume.md) records it. Changing the method (the formula, what counts, values per athlete) does.

## What rests on what

- **Convention:** the priority formula, its levels, the 21 days, the 10 of the divisor and the volume levels. The research gives no figure to rest them on. A weekly score of 10 is about 10 hard sets of a principal muscle, below the 12 to 20 sets that two reviews recommend for growth.
- **Measured:** that more weekly sets give more growth, with diminishing returns, and that half a set for an indirect muscle fits best. Both are the meta-regressions of the research page, read as abstracts.

## Muscles rarely principal

The catalogue has 175 movements. Principal in few of them: hamstrings 5, pecs 9, forearms 10, calves 11 (against 58 for glutes and 48 for quads). Most work on them counts 0.5 or nothing, so reaching a weekly score of 10 takes 20 sets of secondary work, and an athlete who does not train them directly will see them among the priorities most weeks. This is the purpose of the suggestion; the screens call it one. If athletes find these four always flagged, change the divisor per muscle or the catalogue levels, by an issue.

## Alternatives considered

- **A ratio between recent and longer load.** Out of scope of the milestone: it needs weeks of history most athletes do not have.
- **Values set per athlete.** The same: nothing yet shows that they are needed.
- **Showing the volume as a number of sets.** The scores are weighted by effort and by the muscle's level, so they are not sets, and a number would invite the comparison the [research](../../reference/muscle-volume.md#counting-chalkers-scores-against-published-sets) warns against.
- **Using the muscles to strengthen in the proposed Renfo.** A non-goal of the epic.

## Consequences

- A new athlete sees the review only after a first done session, and it is provisional for 3 weeks.
- Changing the factors of ADR 0020 or the muscle levels of the catalogue changes the volume, the fatigue and the priority.
- The home page loses the "Fatigue estimée" map: it moves to the detail view (#386).
