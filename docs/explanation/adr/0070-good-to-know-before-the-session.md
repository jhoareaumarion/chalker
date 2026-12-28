# 0070. Before a session, the app says what is out of the ordinary beyond the nights, and keeps the athlete's fatigue and soreness

- Status: accepted by the owner on 2026-12-25; amended on 2026-12-26 (owner, #1306): the count of short nights joins the finding of last night whenever « Pourquoi » says that night was short, active recovery included, and not only when last night decides the suggestion; the decision stands; what the answers of section 3 do is amended by [0075](0075-progression-of-a-renfo.md)
- Date: 2026-12-25
- Issues: #1254, epic #1253
- Amends: [0061](0061-polar-data-in-chalker.md) section 5, for the app only: the card « Avant ta séance » no longer needs a watch, and holds a block « À savoir »
- Builds on: [0036](0036-estimated-muscle-fatigue.md), [0037](0037-session-rpe.md), [0064](0064-home-page-in-three-sections.md), [0066](0066-local-first-app.md), [0067](0067-encrypted-backups.md)

## Context

« Avant ta séance » reads the nocturnal RMSSD and last night, so it says nothing to an athlete without a watch. Chalker already works out other values that speak of today: the estimated fatigue of each muscle, the load of the last 7 days, the nocturnal heart rate. None of them has a trial that turns it into advice. How the athlete feels does better than objective measures at following the training load, and Chalker never asks it before a session.

The evidence, with what was read of each source, is in [Preparing a session](../../reference/session-preparation.md#beside-the-nights-adr-0070). No study tested this combination in CrossFit.

## Decision

### 1. The suggestion does not change

The RMSSD and last night decide it, with the rule and the values in use (0061). Nothing below changes the session, the suggestion or the main button.

### 2. « À savoir »: two findings at most

A block of the card, after « Pourquoi ». A finding shows only when it is out of the ordinary, in this order; the first two are kept. Without any, the block is left out.

| Order | Finding | Shows when |
| --- | --- | --- |
| 1 | Muscles still fatigued | the estimate of 0036 is « Élevée » for a muscle that today's plan works as principal or secondary |
| 2 | Several short nights | 3 of the last 4 nights are short, as `NightBands` defines it |
| 3 | Load of the last 7 days | it is above each of the 4 blocks of 7 days before, and at least 20 % above their mean |
| 4 | Nocturnal heart rate | its 7-night mean is more than 1 SD above the baseline |

- **These values are conventions**, no source gives them. They live in the reference page and change there; changing the method needs an ADR.
- **The load** follows the tile « Charge 7 j » (0064). Nothing before 4 blocks of history, nor when a session of those 4 blocks has no load: the usual would read too low, and the week too heavy. A session of the last 7 days without a load does not matter: the load is then at least the one said.
- **The 20 % is a rule of display**, so that a week barely above the others is not news. It is no limit not to pass, and the text says neither risk nor advice. A lighter week and a lower heart rate are not said.
- **When last night already decides the suggestion**, the count of short nights joins its finding, in « Pourquoi », and takes no place in « À savoir ».
- **Findings, not instructions.** No alarm colour, no score, no risk of injury.
- **The card opens** when it has a finding, as it does with a suggestion. Without a watch, or before the bands are active, it shows only if it has a finding, and its title is « À savoir ».

### 3. Fatigue and soreness, asked before the session, only kept

Two questions, before the run of a plan of today, with or without a watch. They come before the nights and the findings, which would influence the answer. Each is optional: nothing is prefilled, the last answer is not shown, and a question left out is kept as no answer, never as 0.

**Fatigue: the Rating-of-Fatigue scale, 0 to 10** (Micklewright 2017). It has five descriptions; 1 and 9 have none, and the app says which two they stand between.

| | Original | In the app |
| --- | --- | --- |
| 0 | Not fatigued at all | Aucune fatigue |
| 2–3 | A little fatigued | Un peu de fatigue |
| 4–6 | Moderately fatigued | Fatigue modérée |
| 7–8 | Very fatigued | Grande fatigue |
| 10 | Total fatigue & exhaustion – nothing left | Fatigue totale et épuisement, plus rien à donner |

**Soreness: the 7-point scale of Vickers, 0 to 6.**

| | Original | In the app |
| --- | --- | --- |
| 0 | A complete absence of soreness | Aucune courbature |
| 1 | A light pain felt only when touched / a vague ache | Légère douleur, seulement au toucher, ou vague gêne |
| 2 | A moderate pain felt only when touched / a slight persistent pain | Douleur modérée, seulement au toucher, ou légère douleur persistante |
| 3 | A light pain when walking up or down stairs | Légère douleur en montant ou en descendant les escaliers |
| 4 | A light pain when walking on a flat surface / painful | Légère douleur en marchant sur le plat, ou muscles douloureux |
| 5 | A moderate pain, stiffness, or weakness when walking / very painful | Douleur modérée, raideur ou faiblesse en marchant, ou muscles très douloureux |
| 6 | A severe pain that limits my ability to move | Douleur sévère qui limite mes mouvements |

- **The translation is ours.** No validated French version was found: the app never says « échelle validée ». Nouns rather than adjectives, so that the words fit every athlete. To be read again by another bilingual person before #1256.
- **Level 3 speaks of the legs only**, as the scale was made for them. It is kept as it is: a word of ours there would make it another scale.
- **The words do not change once athletes have answered.** A change of words is a change of scale, and starts the series again.
- **The five drawings of the fatigue scale** are redrawn beside its words: the scale was built and tested with them. The article is under CC BY 4.0: its authors are named where the whole scale is shown.
- **The answers change nothing** in the app for now. They are kept so that trends can be compared later, in an issue of its own. The screen says what they are for (« tu pourras suivre tes tendances au fil des semaines », owner, 2026-12-25), and never that they adjust the session.

### 4. Where the answers are kept

- **With the session**, in a table of the app of their own: the id of the session, the fatigue, the soreness, each null when not given, and when they were given. Not with the day: two sessions in a day have their own answers. Not in `sessions`, whose type is the one of the C# rules, frozen.
- **They follow the run.** They can be changed until « Commencer », are kept with its progress, and are saved with the session at its end. A run given up leaves none. A session typed afterwards is not asked: remembering is not the same measure.
- They are deleted with the session and by « tout effacer », and are in the backup and in the exported file. A backup made before restores without them.
- **Health data:** on the phone and in the encrypted backup only; never in a log or a bug report (0057).

## Alternatives considered

- **One question for both.** One tap less, but heavy legs in a rested body have no right answer. The trial that used them asked them apart.
- **Scales of our own, both from 1 to 7.** Simpler to look at, tested by no one.
- **A scale against « normal »** (4 is normal, as in that trial). « Normal » moves with a tired month, and hides the trend we want to see.
- **The answers weigh in the suggestion.** No trial supports it in functional training. To look at again with answers to read.
- **The cardio dose.** Close to the session load (r = 0.83 to 0.89), and only with a watch.
- **One score of readiness.** Refused by 0064; none is validated.

## Consequences

- An athlete without a watch gets something from the card for the first time.
- One more screen before each run, passed in one tap.
- These rules exist in the app only: no case of comparison with the C#.
- With 3 blocks or fewer of history, or ratings often left out, the finding of the load rarely shows. That is meant.
