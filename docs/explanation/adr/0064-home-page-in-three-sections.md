# 0064. The home page in three sections: « À faire », « Forme », « Progression »

- Status: accepted by the owner, by merging its pull request; the three sections, their names, the order of the cards of « À faire » and the merge of progression and priorities decided by the owner on 2026-12-22
- Date: 2026-12-22
- Issues: #1002, for #1003, #1004, #1005, #1006, #1012 and #1013 (milestone M46, epic #1001)
- Supersedes: in [0048](0048-home-page-of-the-day.md), the order of the page, the blocks Aujourd'hui and En attente as two sections, and « Mes PR » as a section; in [0039](0039-muscle-review.md), the tile of the muscle review on the home page; in [0060](0060-prs-from-wod-and-renfo-lines.md), the block « PR à tenter » on the home page and the order of the PRs to attempt (the largest expected gain first, on the PR board too); in [0061](0061-polar-data-in-chalker.md) section 6, the section « Tendances » of the home page and the calendar week of the load (the last 7 days instead)
- Keeps: [0052](0052-one-new-session-button.md) (one button « Nouvelle séance »), and every rule that computes what the sections show
- Builds on: [0036](0036-estimated-muscle-fatigue.md), [0045](0045-pr-session-and-pr-offers.md), [0059](0059-weight-beside-the-prs.md), [0061](0061-polar-data-in-chalker.md)

## Context

The home page grew one section per milestone: Aujourd'hui and En attente (0048), Régularité (0048), Tendances (0061, #912), PR à tenter (0060), Mes PR (0048), the skillset tiles (#335) and the muscle review (0039). On a phone that is eight sections, in the order they were built, and an athlete scrolls through all of them to answer a question none of them asks.

Chalker's aim is to help the athlete decide: whether to train hard, lighten or recover today, what to strengthen, and what to aim for next. The evidence reviews (the Polar, Garmin and Withings reports behind 0059, 0061 and 0062) say which indicators bear those decisions and which do not:

- **Whether I am fit to train**: the weekly session load against the weeks before is valid in functional training, as a description and never as a risk of injury (the acute:chronic ratio is refuted); the nocturnal RMSSD read in a personal band over 7 days, and the sleep duration, are the values a watch measures well enough. No readiness score of a watch maker is validated.
- **What to work on**: the muscle priority (0039) and the next skill rest on conventions more than on measures; a PR to attempt (0060) and a lift to retest (0048 B7) on the noise of a test.
- **Whether I progress**: records, and records against the weight (0059).

The owner decided on 2026-12-22 to rebuild the page around those questions, in three sections.

## Decision

### 1. Order of the page

From the top, under the date and the greeting, which do not change:

1. the message about completed movements (#430), as today;
2. the banner of unsent sessions, when the phone holds some (section 2);
3. **À faire**;
4. **Forme**;
5. **Progression**.

Nothing else stays on the home page. Each section is short, says what it is about in a few lines, and leads to its detail pages; the detail pages do not change, except where this ADR says so.

### 2. À faire

Validated by the owner on the mockup (#1003) on 2026-12-22.

« À faire » replaces Aujourd'hui and En attente (owner, 2026-12-22; « Agenda » was set aside). It is **one row of cards**, scrolled sideways on a phone like the skillset tiles (#335), and a grid of three columns from 50rem. The cards come in a fixed order, the most useful first (owner, 2026-12-22):

1. **the session of today**: the earliest plan dated today, with « Lancer »; else the latest session done today, with its RPE or the « RPE » chip; the rule of 0048 (#693) does not change;
2. **the sessions to rate**: the done sessions of today and yesterday without a rating, with the « RPE » chip to the rating page; the session of the first card is not repeated;
3. **the plans of past days**, the most recent first, with « Valider » to their edit page (0029);
4. **the PRs found**: one card « N PR trouvés » to `/records/offers` (0045), with « Voir les PR ».

**A card.** A title, a line of context, one action at the bottom; the cards of a row are as high as the highest. The whole card opens its page (the session, the plan, the PRs found), and **a chevron beside the title says so** (owner, 2026-12-22): a phone has no hover. The action is a target of its own: « Lancer », the « RPE » chip, « Valider », « Voir les PR ». A rating already given is shown as the RPE chip, not a button. The card of the sessions list (0048, #609) is no longer used on the home page.

**A session on a card is summed up, never detailed** (owner, 2026-12-22, from a plan of a warm-up, a Renfo of four movements and a Force of 20 minutes):

- the title is the sessions list's: the type and the duration or cap of each part, joined with « + » (« Renfo + Force 20 min »);
- the context says when: « Prévue aujourd'hui », « Hier · 9 tours + 12 », « Faite aujourd'hui · 18:05 »;
- for a plan, a line of movements: the warm-up left out (it counts in nothing), the lifts of the Force parts first, then the other movements in the order of the session; three names at most, then « +N », on two lines at most;
- no sets, reps, loads or pictograms: the session page and « Ta séance » hold them.

**More cards.** With two cards or more, the title row holds « < », the count (« 1 / 3 ») and « > »; the next card shows at the right edge. With one card, or from 50rem, neither the arrows nor the count.

**Unsent sessions are a banner, not a card.** They are sessions that could be lost, not a task among others, so they stay in sight above the section whatever the position of the row: an alert with the offline icon, « 2 saisies à envoyer », « Sur ton téléphone. Elles partiront avec du réseau. » and « Voir » to `/outbox`; « 1 saisie à corriger » when the server refused one. The script counts them from the phone's outbox, as today (`chalkerOutbox.count`); without the script there is no outbox and no banner. The network bar of the shell (#196) does not change.

**« Nouvelle séance »** (0052) stays under the row, in the same place in every case: the primary button when no session of today is shown, a plain one otherwise. With no card, the section says « Rien de prévu aujourd'hui. » above the button; it is never left out.

### 3. Forme

Validated by the owner on the mockup (#1003) on 2026-12-22.

« Forme » says whether I am in a state to train now (owner, 2026-12-22; « Récupération » was too narrow once the regularity is in it). It replaces Régularité and the section « Tendances », with « Voir le détail » to `/trends`, and the watch named under the title when one is connected (#949). It is **four tiles, two by two on a phone, four in a row from 50rem** (owner, 2026-12-22: four sentences were too much text). A tile has a label with a chevron, one figure, what it is compared with, and a small chart; the whole tile is a link (a phone has no hover).

| Tile | Figure | Under it | Chart | Opens |
| --- | --- | --- | --- | --- |
| **Séances** | this week's done sessions out of the target, « 1 / 3 », with « Atteint » when met; the count alone without a target | « 6 sem. sur 8 », the weeks that held the target (at least one session without a target); « Fixer un objectif » without one | the 8 last complete weeks, Monday to Sunday, one cell each (0048 B5) | the target (`/profile/target`) |
| **Charge 7 j** | the session load of the last 7 days, today included, in UA | « +18 % vs 4 sem. »: the gap to the mean of the 4 blocks of 7 days before | 8 blocks of 7 days ending today, in `--load`: the last in the full hue, the mean dashed | « Tendances », its load |
| **VFC de nuit** | the gap in % of the 7-night mean of the RMSSD to the 4 weeks before (0061) | « dans ta zone » or « sous ta zone » / « au-dessus de ta zone »: where that mean sits in the personal band of « Avant ta séance » | the RMSSD of the 7 last nights over the band | « Tendances », the nights |
| **Sommeil** | the mean duration of the last 7 nights, « 7 h 10 » | « moy. 7 nuits » | the 7 last nights, bars from zero, last night in the full hue, the usual duration (4 weeks) dashed | « Tendances », the sleep |

**The load over the last 7 days** (owner, 2026-12-22). The calendar week in progress against whole weeks misleads: on a Monday evening after one session it reads about −80 %. The last 7 days against the mean of the 4 blocks of 7 days before are right every day; a block without a session counts 0, as the weeks did. The regularity keeps the calendar weeks: it describes a habit, not a state. « Tendances » reads the load the same way (section 5), so the two pages give the same figure.

**Colours.** The RMSSD and the sleep keep the colours of « Avant ta séance » (`--hrv`, `--sleep`, their soft hue for the band and the nights before last). The load gets a colour of its own (owner, 2026-12-22): an amber, `--load` and `--load-soft`, warm like effort and none of the alarm hues, checked against `--sleep` and `--hrv` for colour blindness and at 3:1 against the card in both themes; the last 7 days in the full hue, the blocks before in the soft one. « Tendances » takes it for its load. The sessions stay in neutral ink: a habit, not a measure. **No colour for a rise or a fall, no score, no threshold, no risk label** (0061): the position against the dashed mean, the band or the usual duration is what the athlete reads.

**A tile without a value keeps its place** with « — » and why, so the grid keeps its shape: the gap of the load before 4 blocks of history (« Repère après 4 sem. », the figure stays), the RMSSD before its band is active (« Zone après 14 nuits »), the sleep without nights. Without a watch app, « Séances » and « Charge 7 j » only, one row. The section is left out when the athlete has no done session, the case of a new account. The nocturnal heart rate stays on « Tendances »: it would repeat the RMSSD.

**How each tile is read** (from the evidence reviews):

- *Séances*: am I training regularly. A habit, not a state.
- *Charge 7 j*: am I loading more or less than usual. A description, never a risk: the acute:chronic ratio is refuted as an injury predictor.
- *VFC de nuit*: inside its zone is my usual variation; under it several nights running is a sign to cross with the load and how I feel, the only validated use being to lighten then (DeBlauw 2021). Alone it can mislead: it can rise in overreaching.
- *Sommeil*: nights under the usual line. A short night costs strength-endurance (about −10 %) more than maximal strength (about −3 %) (Craven 2022): keep the strength, lighten the volume.

The suggestion before a session (« Avant ta séance », 0061 section 5) stays on « Ta séance » only.

### 4. Progression

« Progression » holds both where I stand and what to work on next (owner, 2026-12-22): a priority only means something from a state. It replaces PR à tenter, Mes PR, the skillset tiles and the tile of the muscle review. **One line per domain**, each written as « where I stand → the next step » and each a link to its page. One line per domain also settles how the three kinds of suggestion are ordered: they are not mixed into one list.

1. **Force**, to `/prs`:
   - the first PR to attempt, **the one with the largest expected gain in %** (the estimate over the PR, minus 1; the newest set on a tie), with the lift's pictogram, « Back squat · 1RM », « 105 → ≈ 110 kg » and the gain « +5 % », « Prévoir » at the bottom, or « Prévu mer. 23 » when a plan holds it (0060), and « + 2 autres PR à tenter » to the page « PR à tenter » (below). The order replaces « the newest set first » of 0060, on the PR board too (owner, 2026-12-22): a 1RM varies by about 3.3 % from one test to the next and the smallest real change is about 5 % ([pr-attempts.md](../../reference/pr-attempts.md)), so the largest gain is the PR most worth a session, where the newest set says nothing of that. The set it comes from stays on the lift page and the PR board;
   - else the lift to retest (0048 B7), its PR and its age, with « Retester »;
   - else the latest PR, « Dernier PR : … »;
   - with no record, « Aucun PR pour l'instant » and « Enregistrer un max ».
2. **Skills**, to the tree of the skill's skillset: « 18/34 acquis → Strict pull-up ». The next skill follows the athlete's priority (owner, 2026-12-22): **the first skillset, in the athlete's order (`/skills/order`), that has something to work on**; in it, the started skill closest to its goal (3/5 before 1/5), else its first available skill in tree order. A complete skillset is skipped. This is the order the skillset tiles already use (started skills first, then available ones); the closest skill across all skillsets was set aside, since it would ignore the order the athlete chose. With every skill achieved, the count alone.
3. **Muscles**, to `/muscles`: « À renforcer : ischios, mollets, pectoraux », the muscles of « Priorité haute » (0039), three at most, else those of the next level; « Rien à signaler. » with none; with no done session, one sentence that says to record one. « Provisoire » under 21 days of history, and the note « une suggestion, pas une mesure », as 0039 requires.

**The page « PR à tenter »** (`/prs/attempts`, owner, 2026-12-22): the PR board shows a PR to attempt only as a « ≈ » in the cell of its lift, among every lift, so « + 2 autres » opens a page of its own, with a way back to the home page; it is not a tab of « Haltéro ». It lists every PR to attempt in the order of the tile, one card per lift as the former home block of 0060 (pictogram and name to the lift page, one row per rep count with its gain, the set it comes from linked to its session, « Prévoir » or « Prévu … », « Ignorer »), then « À retester », the lifts of 0048 B7 with « Retester », which had only a question on the home page. It has no empty state (owner, 2026-12-22): « + N autres » shows only when the page holds more than the tile's PR, a lift to retest included (« + 1 à retester » when that is all), and with nothing left, after « Ignorer » on the last card or from an old address, the page sends back to the home page.

The section is always shown: each line has its empty state, which says how to fill it. The skillset rings leave the home page; they are on `/skills` already. The body map stays, small (owner, 2026-12-22): front and back, in the priority blues of 0039, over the names of the tile Muscles, which name the muscles it colours; none when there is nothing to report or no done session. The list of the latest PRs leaves it too; the PR board shows them.

**Benchmarks** (0047) get no line: Chalker has no rule that says which benchmark comes next, and a line that only repeats a score is not a next step. A later milestone can add one.

### 5. « Tendances »

The load of « Tendances » is read over blocks of 7 days ending today, as the tile (section 3): the figure is the last 7 days, its gap is to the mean of the 4 blocks before, and the chart shows 8 blocks of 7 days, the last one complete. This replaces the calendar week of 0061 section 6 for the load; the nights and the sleep do not change. The rest of the page does not change with this ADR. Two of its contents are to be reviewed with the owner before any change, in an issue of their own: the weekly « dose cardio » (Edwards' TRIMP), which follows the session load closely (r = 0.83–0.89) and covers only the sessions linked to a workout with zones; and the spread of the bedtimes, which none of the evidence reviews backs.

### 6. What does not change

- Every rule that computes what the sections show: the session of today and the sessions to rate (0048), the regularity (0048 B5), the trends and the bands (0061), the PRs to attempt (0060), the retest (0048 B7), the skill states (0007), the muscle priority (0039). The sections read them; they compute nothing new and store nothing.
- Each section reads only the athlete's own data (0005). No health value is logged (0057).
- The home page works without the script: the row of « À faire » is a list that wraps, « < » and « > » are the script's, and the banner needs the script, as the outbox does.

## Consequences

- The home page holds three sections instead of eight, in an order that follows a decision: what is planned, whether I can do it, what I aim for next.
- The skillset rings and the cards of the sessions list leave the home page, one tap away; the body map shrinks to a small map on the tile Muscles.
- A session to rate can be the third card of the row. The count and the next card at the edge are what keep it from being missed; if athletes still miss it, the order is the place to change, not a second section.
- The cards of « À faire » are a new component of the design system, of one size for every kind; the card of the sessions list is no longer used on the home page.
- `features.md` (Home, Trends) and the mockup index change with the stories.

## Alternatives considered

- **Four sections, Progression and Priorisation apart**: priorities come from the same records, skills and muscles as the state; two sections would show the same domains twice.
- **« Agenda »** for the first section: the owner did not want it; « Aujourd'hui » no longer fits since the section holds yesterday's ratings and past plans.
- **« Récupération »** for the second: too narrow once Régularité and the load are in it, and it suggests a diagnosis.
- **Unsent sessions as a card**: they could sit out of sight at the end of the row, while they are the only item that can lose data.
- **A readiness score** combining the load, the RMSSD and the sleep: no such score is validated, the watch makers' included, and 0061 chose to describe rather than judge.
- **Keeping the sections and reordering them**: the page would stay a list of what was built, and still need eight sections.
- **The dose cardio on the home page**: it repeats the load for the sessions it covers and leaves the others out.

## Implementation

- #1003: mockup of the whole page, its states (one card, four, none; the banner; without a watch app; a new account; from 50rem), light and dark. The owner merges it.
- #1004: « À faire », its cards and the banner.
- #1005: « Forme ».
- #1012: the load of « Tendances » over the last 7 days.
- #1013: the page « PR à tenter ».
- #1006: « Progression ».
