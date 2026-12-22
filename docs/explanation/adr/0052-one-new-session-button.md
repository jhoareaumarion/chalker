# 0052. One button, « Nouvelle séance », asks the kind of session first; for a WOD, the date says whether it is done or to come

- Status: accepted by the owner on 2026-12-18; amended the same day by the owner, on the mockup (#703): a fifth kind, « Renfo libre », opens an empty form, and the kinds stand in two sections; amended by [0053](0053-wod-libre-step-by-step.md) on 2026-12-19 (« Libre » opens the form one step at a time, with #748); the action sheet comes back for « Prévoir » on the PR board ([0063](0063-tabs-for-the-pr-section.md), 2026-12-22)
- Date: 2026-12-18
- Issues: #702, for #703 and #704 (epic #607)
- Amends: [0041](0041-whiteboard-photo-reading.md) (where the photo is chosen), [0047](0047-benchmarks.md) (the choice « Benchmark » or « Personnalisée »), [0048](0048-home-page-of-the-day.md) (the buttons of Aujourd'hui) and [0049](0049-plan-any-session-and-planned-wods.md) (« Planifier une séance » and the plan mode of the form)

## Context

Aujourd'hui shows two buttons side by side (ADR 0048):

- « Faire une séance » opens a form that logs a session already done, or the photo of a whiteboard. Its name suggests starting one, and « Faire la séance » is the name of the guided run (ADR 0032).
- « Planifier une séance » asks the kind of session, then prepares a plan (ADR 0049).

The two overlap: a date to come typed in the first already makes a plan (#257). The athlete has to choose between two close names before saying what they want to log or plan.

The owner decided on 2026-12-18:

- **one button** replaces the two;
- it opens **« Quel type de séance ? »** first, the page that exists, with its four kinds: the kind dictates the rest;
- **the photo of the whiteboard is in « Quel WOD ? »**, beside Benchmark and Libre.

## Decision

### One button, two pages of choice

- The button is **« Nouvelle séance »**, the name it has in the sessions list. In Aujourd'hui it stands alone, in every case, primary when no session is shown and plain otherwise (#693). Home page and sessions list open the same page.
- **`/sessions/choose`**, « Quel type de séance ? »: the four tiles of `/sessions/plan/kind`: WOD, Renfo Haltéro, PR, Renfo Skill. Renfo Haltéro, PR and Renfo Skill open their existing pages (`/prs/renfo`, `/prs/session`, `/skills/renfo`), unchanged: the application prepares the session, so it is a plan. A fifth tile, **« Renfo libre »**, is described below. **The tiles stand in two sections**: « Ta séance » (WOD, Renfo libre), which the athlete enters, done or to come; then « Séance proposée » (Renfo Haltéro, Renfo Skill, PR), which the application prepares.
- **`/sessions/choose/wod`**, « Quel WOD ? »: Benchmark, Libre, and, when photo reading is on, the two ways to give a photo (camera, gallery).
- Their texts no longer speak of planning only. **The back arrow leads where the athlete came from** (owner, 2026-12-18): the home page by default; the sessions list when its own button opened the page, with `?from=sessions`, which « Quel WOD ? » carries along and back. The tab shown as current follows. Any other value counts as the home page. The phone keeps one copy of a page whatever its query string (ADR 0025), so offline the arrow may lead to the other of the two.
- **The action sheet of « Nouvelle séance » goes**: the button is a plain link, with or without script. The photo rows move to « Quel WOD ? » with their behaviour (reduced on the phone, sent as soon as chosen, unavailable offline with the reason, ADR 0041). They need the script, so without it they are not shown.

### For a WOD, the date decides

Benchmark and Libre lead to the ordinary form, dated **now**, the more frequent case being a WOD just done. There is no plan mode to choose any more: the form follows its date and time, compared with the current time in the athlete's zone (ADR 0043).

| Date and time | Score of the WOD | RPE | Button | Saved as |
|---|---|---|---|---|
| now or past | asked, required | asked, optional | « Enregistrer la séance » | a done session |
| to come | hidden, with the line « Le score se saisit une fois la séance passée. » | hidden | « Planifier » | a plan |

- The first-party script switches the form as soon as the date changes, in both directions. It applies to the form of a new session however it was filled: by hand, from a benchmark, from a photo, or with « Refaire un autre jour », whose starting date does not change (the next day without a WOD, now with one).
- **Nothing typed is lost silently.** When the date moves to the future, a score or an RPE already typed is hidden, kept in the page and in the draft kept on the phone, and not sent; a message says that it will not be saved with the plan. When the date comes back to the past, it shows again. An answer of the server with errors does not lose it either.
- **The server stays the judge**, with the rules of ADR 0049: the score is required once the session's date and time are past, and a score sent with a date to come is refused on its field. An RPE sent with a date to come is ignored, as it is today: a plan has none. If the phone's clock is wrong, the server's answer shows the form in the right state.
- **Without script** the form cannot follow the date: it shows every field, the hint of the date says that a date to come plans the session, and that its score and RPE are typed later, and the server's rules do the rest.
- The correction of a saved session, and the validation of a plan, do not change.

### « Renfo libre »

A shortcut for the Renfo of the athlete's choice, done or to come: it opens the empty form of a new session, **`/sessions/new?type=accessory`**, its first part already a Renfo. Nothing is proposed and nothing else is filled. The form is the one above: dated now, it follows its date, a Renfo having no score. An unknown `type` is ignored. Offline, the phone keeps one copy of the form whatever its query string (ADR 0025), so the script chooses the type from the address.

### Old addresses

- `/sessions/plan/kind` and `/sessions/plan/wod` redirect to the two pages. The pages kept offline list the new ones instead.
- **`plan=1` goes**, from the form, the catalogue and the version step. An old address that carries it opens the same page, dated now. A plan waiting in the outbox with that address is still saved: its date to come makes it a plan.
- The refusal « Une séance planifiée est à venir » (`PlanNotAhead`) goes: a past date is now a done session, whose score is required.

## Alternatives considered

- **Keep the two buttons and rename « Faire une séance » to « Noter une séance ».** Clearer names, but still two ways in to the same form.
- **Keep only « Planifier une séance »** for both uses. Nobody looks there for a way to log the WOD they have just done.
- **Every choice on one page** (photo, Benchmark, Libre, Renfo Haltéro, PR, Renfo Skill). One step fewer for a WOD, but the owner prefers the existing page of four kinds.
- **A choice « Déjà faite » or « À venir » in the form.** It repeats the date and can contradict it.
- **Drop the score when the date moves to the future.** A slip on the date would lose it.

## Consequences

- **Logging a WOD takes one more tap**: the kind, then the WOD, where the sheet offered the photo and the form at once.
- **Planning a WOD means changing the date**, which plan mode set to the next day.
- The action sheet (design system D53) has no use left in the application: #704 removes it from the code, #703 from the mockups and the design system.
- Nothing changes in the database.
- #703 draws the button, the two pages, « Renfo libre », and the form in its two states, the message about a hidden score included. #704 builds them, and brings `features.md` and the two exceptions of `architecture.md` (the sheet, the photo) in step.
