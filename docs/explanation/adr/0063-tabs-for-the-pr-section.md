# 0063. « PRs » becomes « Haltéro », with tabs « PR | Progrès | Lifts » in the look of a session's bar; « Prévoir » opens the action sheet

- Status: accepted by the owner, by merging its pull request; the owner decided the tabs, the sheet, the name « Haltéro » and the look of the tabs on 2026-12-22
- Date: 2026-12-22
- Issues: #973, for #971 and #972 (milestone M42); #991 (decision 7, asked by the owner on 2026-12-22)
- Amends: [0033](0033-changelog-from-pull-requests.md) (the names of the pages in a `Changelog:` line: « Haltéro » in place of « PRs »); [0052](0052-one-new-session-button.md) (the action sheet had no use left and was removed: « Prévoir » brings it back); [0059](0059-weight-beside-the-prs.md) (section 4: « Progrès » was not linked while no lift qualified)
- Builds on: [0045](0045-pr-session-and-pr-offers.md), [0059](0059-weight-beside-the-prs.md)

## Context

The bottom of the PR board grew one button per milestone. With « Progrès » (#893) it stacks four full-width buttons above the tab bar of the application: « Progrès », « Prévoir un renfo », « Prévoir une séance PR » and « Enregistrer un max ». On a phone they take a large part of the screen, and they are of two kinds:

- **views** of the same records: « Progrès », and the link « Tous les lifts » at the top of the board;
- **actions** that create something: a record, a planned PR session, a planned Renfo.

The owner asked on 2026-12-22 whether tabs, as in the page of a session, could lead to other pages. A tab promises another view; one that starts a form breaks that promise, so actions do not become tabs. With the tabs, the section holds more than the PRs: the records, « Progrès », the catalogue of lifts, the planning of a PR session or a Renfo. Its name, « PRs », names one of its contents only.

## Decision

1. **« PRs » becomes « Haltéro »** (owner, 2026-12-22): in the tab bar of the application and as the title of the section. Beside « Skills » it names the domain, the bar on one side and the body on the other, and Chalker already says « Renfo Haltéro » for the barbell lifts. The word « PR » keeps its meaning everywhere else (« Mes PR », « Nouveau PR ! », « séance PR »), and the addresses do not change (`/prs`, `/lifts`), for bookmarks and the copies kept on the phone. The names of the pages in a `Changelog:` line become Accueil, Séances, Haltéro, Skills, Profil (amends 0033), in `CLAUDE.md` too.
2. **Tabs at the top of the section**: « PR » (`/prs`, the board), « Progrès » (`/prs/progress`), « Lifts » (`/lifts`). They have **the look of the bar of a session's page** (owner, 2026-12-22, `.anchor-bar`, #899): a band stuck to the top, the three names side by side, the current one in full ink and underlined. Here they are links to other pages, the current one marked with `aria-current="page"`, not jumps within the page. The same three on the three pages, in that order. « Lifts » replaces the link « Tous les lifts ».
3. **« Progrès » is always a tab** (owner, 2026-12-22), so that the tabs never move. While no lift has two records with a ratio, its page says what fills it (records with a weigh-in in their 7 days, two for a lift) instead of redirecting. The only exception is the setting of « Poids » (0059): when the athlete hid their weight, the tab is not shown and `/prs/progress` redirects to `/prs`. That is a choice about privacy, and it wins over stable tabs. This replaces « It is not linked while no lift qualifies » of 0059, section 4.
4. **The bottom of « PR » keeps two buttons**: « Enregistrer un max », the primary one, and « Prévoir ».
5. **« Prévoir » opens the action sheet** (design system D53, owner, 2026-12-22), as « Nouvelle séance » did before 0052: an `h2`, the rows « Séance PR » (`/prs/session`) and « Renfo » (`/prs/renfo`), each with an icon and one line saying what it prepares, then « Annuler ». The sheet is an enhancement of a link (architecture rules 3 and 9): without the script, « Prévoir » goes to a page with the same two choices. Both rows go to pages that work without the script and offline as before, so the sheet needs no exception of its own.
6. The sheet comes back to the design system as it was removed (#704): its CSS, its section of `components/actions.md`, its specimen. Its use is now « Prévoir ».
7. **A tab changes the content in place** (owner, 2026-12-22, #991). The three stay links to complete pages; the script fetches the page of the tab, puts its `main` in place of the current one, and sets the address and the title. It replaces the entry of the history, so « Retour » leaves the section instead of going back through the tabs. The link is followed as before whenever that cannot be done: no script, a copy kept on the phone, no answer within 2 seconds, a redirect or a sign-in that has ended, or a release that changed the scripts or styles. The three tabs are not loaded at once: the section would open more slowly and could show records that have changed since.

The mockup (#971) settles the order of the rows, the texts of the empty state and of the page without script. The PR session, the Renfo and the form of a record do not change.

## Consequences

- One action less on the board, and « Progrès » and « Lifts » are one tap from each other.
- « Haltéro » is read by some as the Olympic lifts only (snatch, clean and jerk); in Chalker it already means every barbell lift.
- Planning a PR session or a Renfo from the board takes one more tap, the row of the sheet. « Quel type de séance ? » still offers both directly (0052).
- An athlete without any weigh-in sees a tab « Progrès » whose page explains how to fill it. Until then it shows no ratio, no weight and nothing about another athlete (0059).
- « Progrès » stays out of the copies kept on the phone (0059). Offline, its tab leads to the offline page, like any page that has no copy.

## Alternatives considered

- **Every button as a tab**, as first asked: tabs that start a form or a plan break what a tab promises, and the action bar would be empty.
- **The 1RM / 3RM / 5RM tabs of a lift page** (`.tabs`, buttons side by side), which are already links to other pages: a group of buttons at the top of the section, where the owner wants the quieter bar of a session (2026-12-22). One look then serves two behaviours, a jump within a page and a change of page; both show another part of the same thing, and `aria-current` tells assistive technology which.
- **Keeping « PRs »**: the section is no longer the PRs alone. « Force » was the other name: it is also the name of a part of a session, which would be confusing.
- **Hiding « Progrès » while no lift qualifies**, as 0059 had it: the other tabs would move when it appears.
- **« Prévoir » going straight to « Quel type de séance ? »**: it offers WOD and Renfo Skill too, which do not belong to the PR section.

## Implementation

- #971: mockup of « Haltéro » in the tab bar, the tabs in the look of a session's bar, the two buttons, the sheet open (phone, and a centred window from 800 px), the page without script, « Progrès » empty and filled, and the board with the weight hidden; it brings the sheet back to the design system. The owner merges it.
- #972: builds them, renames the section everywhere it is named (tab bar, titles, `CLAUDE.md`, ADR 0033's list), and brings `features.md` and `architecture.md` (the sheet among the enhancements) in step.
