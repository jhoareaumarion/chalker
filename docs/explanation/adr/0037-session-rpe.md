# 0037. One optional rating of effort per done session

- Status: accepted by the owner on 2026-12-14; « counts in no other figure » amended by [0059](0059-polar-data-in-chalker.md): the rating × the duration is the session load
- Date: 2026-12-14
- Issues: #391
- Builds on: [0032](0032-run-a-planned-session.md), [0025](0025-offline-mode.md)

## Context

The owner wants to record how hard a session felt, to compare it later with the [estimated fatigue](0036-estimated-muscle-fatigue.md). The reps in reserve of [ADR 0021](0021-effort-zones-of-a-set.md) rate one set from its load; nothing says how the athlete lived the session.

## Decision

A done session holds one rating, from 1 to 10, or none. It is asked, never required, at the end of a run, in the session form and on the card of a session of today or yesterday. Nothing is preselected. Ten buttons coloured from green to dark red, one sentence for the chosen value.

The words are those of the OMNI resistance exercise scale (Robertson et al., 2003), which the owner preferred to the CR-10 of Foster et al. (2001):

| Value | Label | Value in the original (0 to 10) |
| --- | --- | --- |
| 1 | Extrêmement facile | 0 |
| 2, 3 | Facile | 2 |
| 4, 5 | Assez facile | 4 |
| 6, 7 | Assez difficile | 6 |
| 8, 9 | Difficile | 8 |
| 10 | Extrêmement difficile | 10 |

The rating counts in no other figure.

## Evidence and conventions

- OMNI-RES was validated on sets of curls and knee extensions in 40 young adults, not on whole sessions ([Robertson et al.](https://journals.lww.com/acsm-msse/fulltext/2003/02000/concurrent_validation_of_the_omni_perceived.24.aspx)). The article was not read: the labels come from the usual description of the scale, and search summaries show its ends and part of the middle.
- Rating a whole session is the session-RPE method, studied with CR-10, including on [functional fitness workouts](https://pmc.ncbi.nlm.nih.gov/articles/PMC6162408/). Foster asked about 30 minutes after the session; the end of a run asks sooner, the card allows later.
- The French words, the shift to 1-10, the odd values, the sentences and the colours are ours.

## Alternatives considered

- **CR-10 of Foster.** The best studied for sessions, but 6, 8 and 9 have no word.
- **Reps in reserve.** It rates a set, not a session.
- **A rating per set or per part.** More to type, more likely left empty.
- **A slider or a list.** A slider shows a value before a choice; a list hides the scale.

## Consequences

- Using the rating in the fatigue estimate or the muscle map changes a method, and needs its own ADR.
- Ratings of this scale do not compare exactly with published CR-10 figures.
