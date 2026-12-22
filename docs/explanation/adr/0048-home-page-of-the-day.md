# 0048. The home page starts with what to do today, what waits, my regularity and my PRs; a lift trained since an old PR is offered for a retest

- Status: accepted by the owner on 2026-12-17; amended the same day after the owner reviewed the mockup (#609): the cards of Aujourd'hui and of the session to rate are those of the sessions list, and « Planifier une séance » stands beside « Faire une séance »; the amendment accepted by the owner on 2026-12-17; amended on 2026-12-18 by the owner (#693): Aujourd'hui shows at most one session, a session done today included, and En attente keeps the rest, with the chip; amended by [0052](0052-one-new-session-button.md) on 2026-12-18 (one button « Nouvelle séance » in Aujourd'hui instead of two); amended by [0060](0060-prs-from-wod-and-renfo-lines.md) on 2026-12-21 (a block « PR à tenter » after Régularité, which hides the retest question while shown); the session-RPE load left out on purpose comes back with [0061](0061-polar-data-in-chalker.md), described and without warning; the order of the page, Aujourd'hui and En attente as two sections and « Mes PR » as a section superseded by [0064](0064-home-page-in-three-sections.md) on 2026-12-22 (« À faire », « Forme », « Progression »)
- Date: 2026-12-17
- Issues: #608, for #609, #610, #611, #612, #613, #614, #623 and #693 (epic #607); research #605 and #606
- Extends: [0029](0029-planned-sessions-and-proposed-renfo.md), [0032](0032-run-a-planned-session.md), [0037](0037-session-rpe.md), [0039](0039-muscle-review.md) and [0045](0045-pr-session-and-pr-offers.md); sits with « Faire une séance » of [0047](0047-benchmarks.md)

## Context

The home page shows the skills (one tile per skillset) and the muscle review (ADR 0039), under the message about movements the seed has completed (#430). It does not say what the athlete has to do today. What would tell it exists, on other pages:

- a plan dated today, run from `/sessions/{id}/run` (ADR 0029, 0032);
- a done session of today or yesterday with no rating, asked on its card in the sessions list (ADR 0037);
- Force sets of older sessions offered as PRs, in « PR trouvés » at `/records/offers` (ADR 0045);
- sessions kept by the phone's outbox, at `/outbox` (ADR 0025);
- a plan of a past day, still a plan until validated (ADR 0029);
- the PRs, with their gain, derived by `PrRules.PrsAtTheirDate` and shown on the PR board.

Two more features were kept only if research supported them, and the owner decided on 2026-12-17 after reading it:

- **B5, regularity: kept as regularity only.** [Weekly regularity and training load](../../reference/training-load.md) (#605) found support for a weekly target and a regularity that a missed week does not wipe out (goal setting, habit, streak research), none of it specific to CrossFit. It found none for showing a session-RPE load now: Chalker stores no session duration, the rating is optional and recent, and its scale is not the CR-10 the method was validated with. No source supports a warning about injury from comparing weeks.
- **B7, a next goal: kept as lifts only.** [Suggesting one next goal](../../reference/next-goal.md) (#606) found that a retest is worth it when enough time has passed for a gain to exceed the noise of a test (about 5 %), which it puts at 3 to 6 months for a trained athlete, and only if the lift was trained in between: weekly tests without training changed nothing. Nothing measured says when a skill would be acquired, and the muscle priority and the available skills are already on the page. The owner also asked for the same lifts to be shown in the lift picker of the PR session (#623).

## Decision

### Order of the page

From the top, under the date and the greeting:

1. the message about completed movements (#430), as today;
2. **Aujourd'hui** (A1), always shown;
3. **En attente** (A2), only when something waits;
4. **Régularité** (B5), from the athlete's first done session;
5. **Mes PR** (A3 and B7), only when it has a recent PR or a lift to retest;
6. the skills, then the muscle review, as today.

Every new block that has nothing to say is left out, not shown empty: the page stays a list of things to do on a phone, not a dashboard. Each block reads only the athlete's own data (ADR 0005) and stores nothing, except the weekly target of B5.

"Today" is the date in the athlete's zone (ADR 0043), as everywhere else.

### Aujourd'hui (A1, #610)

- **At most one session** (owner, 2026-12-18, #693), the first that exists of: the **earliest plan dated today** (the athlete's zone), by its time, then its creation; it stays while its time has passed, and once it is done the next one of the day takes its place; else the **latest session done today without a rating**; else the **latest session done today**, with its RPE. Rating the session shown does not empty the block.
- **It is the card of the sessions list, as it is there** (owner, on the mockup): one markup for both pages, with its name, « Planifiée » and the « Lancer » chip of its score band for a plan, which opens `/sessions/{id}/run` (ADR 0032), or the chip « RPE » asking for the rating, or the RPE given (ADR 0037); and its parts with their movement tiles. It opens the session's page as in the list. Nothing is added to it: no time, place or estimated length that the list card does not show.
- **With none of these**, no session is shown and the block says « Rien de prévu aujourd'hui. », whatever is planned on later days: the sessions list holds them. The next-plan card is gone.
- **« Faire une séance »** (#604, ADR 0047) stands in this block in every case: it is what to do today when nothing is planned, a plan does not forbid logging another session, and it is a plain button when a session of today is shown, the primary button otherwise (#693). « Planifier une séance » stands beside it in every case (owner, 2026-12-17), and opens the choice of the kind of session to plan (#643, #645); no other shortcut stands there. The mockup places them.
- A plan of a past day is not shown here but in En attente.

### En attente (A2, #611)

One line per thing that waits, in this order. With none, the block is left out.

- **A session to rate.** A done session of today or yesterday with no rating (`AsksRating`, ADR 0037), except the one Aujourd'hui shows (#693). It is **the card of the sessions list**, under its day separator, one markup for both pages (owner, on the mockup), with the chip « RPE » of its score band, which opens the rating page `/sessions/{id}/rpe`; the full-width button of the first version (`.btn-rpe`) is gone (#693). Once rated, the card leaves the block. Nothing is preselected and nothing is required: an athlete who never rates sees the card only for two days.
- **PR offers.** When « PR trouvés » holds Force sets (`OffersModel.Count`, ADR 0045), one line with their count opens `/records/offers`.
- **Sessions not sent.** The outbox is in the phone's IndexedDB, unknown to the server. The page holds the line hidden; the first-party script counts the outbox (`chalkerOutbox.count`) and shows it with that count when it is not empty. It opens `/outbox`. Without the script there is no outbox either, so nothing is lost.
- **A plan of a past day.** A session still `is_planned` dated before today: one line per plan, the most recent first, naming it and its date, which opens its edit page, where « Modifier » reads « Valider » (ADR 0029). Deleting it is done there as for any session.

### Régularité (B5, #613)

- **The week** runs from Monday to Sunday, in the athlete's zone. A **done** session counts once, whatever its parts; plans count nothing.
- **A weekly target**, optional, set in the profile beside the other defaults: a number of sessions a week from 1 to 7, or none. It is stored per athlete, in a nullable column `athletes.weekly_target`.
- **This week**: the done sessions so far, and with a target « 2 sur 3 cette semaine » with a bar; without one, the count alone.
- **The regularity** counts, among the last **8 complete weeks**, those that met the target, or without a target that held at least one done session: « 6 semaines sur 8 ». It is not a streak: a missed week lowers it by one and never resets it, and it comes back as the week leaves the window. Before 8 complete weeks since the athlete's first done session, it counts over the weeks there are (« 2 semaines sur 3 »), and with none complete it is left out.
- **No reward, no congratulation, no reproach**, and no comparison with other athletes. A target met is shown as such, a week missed as a number.
- **Left out on purpose**: the session-RPE load, monotony, strain and any comparison of a week with the previous ones (#605). A load could come back once runs store their start and end and athletes rate most sessions; then as a fact, « plus chargée que les 4 précédentes », never as a risk.

The 8 weeks and Monday are conventions. The research gives no window; 8 weeks is two months, long enough that one missed week weighs an eighth, short enough to follow a change of habit.

### Mes PR (A3, #612)

- **A recent PR** is a record that was a PR at its date (`PrRules.PrsAtTheirDate`, per lift and rep count) and is dated within the last **90 days**. A first record of a lift and rep count is shown only when it comes from a session (`session_id` set, ADR 0045): the maxes typed on the first arrival (ADR 0044) or from memory would otherwise fill the block with « premiers PR » the athlete did not just make.
- The block shows the **3 most recent**, by date then creation, each with the lift's pictogram and name, the rep count (« 1RM », « 3RM », « 5RM »), the load, the date, and the gain on the previous PR as the green chip of ADR 0045. A first PR from a session reads « Premier PR » instead of a gain. Each opens the lift's page.
- PRs stay derived from the records, never stored (ADR 0007).

### A lift to retest (B7, #614 on the home page; #623 in the picker)

One domain function, `PrRetests`, gives the candidates. It reads the athlete's records and their done sessions, and stores nothing.

- **A candidate** is a lift and a rep count of 1, 3 or 5 for which the athlete has a record, whose **current PR is at least 12 weeks old**, and that the athlete **trained since the PR's date**: at least **3 done sessions** after it with a Force part of that lift (warm-up sets aside), or **one done Renfo** planned for it (`planned_lifts`, ADR 0046).
- **On the home page**, at the top of Mes PR, one candidate at most, as a question with no counter and no reward: « Ton PR de Back squat (5RM, 100 kg) date de 4 mois. Prévoir une séance PR ? ». It opens « Prévoir une séance PR » with the lift and rep count chosen (`/prs/session?lift=<id>&reps-<id>=<reps>`, the address the picker reads, ADR 0045).
  - **None** when the athlete has a plan dated today (a session done today changes nothing, #693) or En attente holds PR offers: the athlete already has something to do.
  - Otherwise **the candidate trained most recently** wins; then the oldest PR; then the lowest rep count.
  - Mes PR is shown when it has a candidate, even with no recent PR.
- **In the lift picker of « Prévoir une séance PR »**, every lift with a candidate is marked on its tile, with the rep count or counts and the age of the PR (« 5RM · 4 mois »). The mark has words for screen readers, not a colour alone. A plan for today or offers waiting change nothing there. Ticking a marked lift chooses the candidate's rep count, the lowest when several, which the athlete can change. Whether marked lifts also come first in their family is left to the mockup.
- **What it cannot see**: training outside Chalker, an injury or a pause on purpose, a lift that is no longer a goal. "Trained since" answers the first and last in part: a lift the athlete stopped training is not offered.

The 12 weeks, the 3 sessions and the order are conventions ([next-goal](../../reference/next-goal.md)): the 12 weeks sit at the low end of the 3 to 6 months the research infers for a trained athlete; a beginner, who progresses faster, gets their PRs from ordinary Force sets anyway (ADR 0045). They are constants of `PrRetests`; changing one needs no new ADR.

### Left out

- **Skills and the muscle priority as a next goal** (#606): the page already shows both; nothing measured says which skill is nearest.
- **A benchmark to redo**: a candidate of its own once M22 has shipped (ADR 0047), in another issue.
- **A dashboard of figures**: volume, fatigue and history stay on their pages.

## Alternatives considered

- **A streak of weeks in a row.** Simple and familiar, but a broken streak lowers later engagement unless it can be repaired, and a rest week or an injury would break it ([training-load](../../reference/training-load.md)). A count over a window keeps the habit without the reset.
- **A session-RPE load with a warning.** Rejected for now (#605): no duration, few ratings, an unvalidated scale, and no evidence for a warning.
- **A suggestion from every source** (skill, lift, muscle) ranked by a score. More to explain, and only the lift rests on measured rates of gain (#606).
- **Showing every recent PR.** The PR board does; the home page keeps three.
- **The pending actions as a badge on the navigation.** A badge says that something waits, not what; the rating is quicker done on the line itself.

## Consequences

- #609 draws the blocks in the states listed here, and the marked tiles of the picker.
- #610 builds Aujourd'hui from the card of the sessions list, moved into a partial both pages render, and sits with #604, whichever ships first.
- #611 reuses the same card with its full-width rating button linking to the rating page, `OffersModel.Count` and `chalkerOutbox.count`; the home page becomes a page whose content the script changes after load.
- #612 and #614 add `PrRetests` in the domain and the Mes PR block; #623 reuses `PrRetests` in the PR session picker.
- #613 adds `athletes.weekly_target` (a migration, nullable, no default) and its field in the profile; `data-model.md` gains the column. A reset of the account (#554) clears it with the rest.
- The home page makes more queries. Each reads the athlete's own rows over at most 90 days, or their records and Force parts since their oldest PR; no cache is added unless it shows slow.
