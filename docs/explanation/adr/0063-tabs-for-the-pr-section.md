# 0063. The PR section has tabs « Records | Progrès | Lifts »; « Prévoir » opens the action sheet

- Status: accepted by the owner, by merging its pull request; the owner decided the tabs and the sheet on 2026-12-22
- Date: 2026-12-22
- Issues: #973, for #971 and #972 (milestone M42)
- Amends: [0052](0052-one-new-session-button.md) (the action sheet had no use left and was removed: « Prévoir » brings it back); [0059](0059-weight-beside-the-prs.md) (section 4: « Progrès » was not linked while no lift qualified)
- Builds on: [0045](0045-pr-session-and-pr-offers.md), [0059](0059-weight-beside-the-prs.md)

## Context

The bottom of the PR board grew one button per milestone. With « Progrès » (#893) it stacks four full-width buttons above the tab bar of the application: « Progrès », « Prévoir un renfo », « Prévoir une séance PR » and « Enregistrer un max ». On a phone they take a large part of the screen, and they are of two kinds:

- **views** of the same records: « Progrès », and the link « Tous les lifts » at the top of the board;
- **actions** that create something: a record, a planned PR session, a planned Renfo.

The owner asked on 2026-12-22 whether tabs, as in the page of a session, could lead to other pages. The anchor bar of a session (#899) jumps to sections of one page. The 1RM / 3RM / 5RM tabs of a lift page are links to other addresses: they are the model for tabs that change page. A tab promises another view; one that starts a form breaks that promise, so actions do not become tabs.

## Decision

1. **Tabs at the top of the PR section**: « Records » (`/prs`), « Progrès » (`/prs/progress`), « Lifts » (`/lifts`). They are the `.tabs` of the lift page: links, the current one marked with `aria-current="page"`, the same three on the three pages, in that order. « Lifts » replaces the link « Tous les lifts ».
2. **« Progrès » is always a tab** (owner, 2026-12-22), so that the tabs never move. While no lift has two records with a ratio, its page says what fills it (records with a weigh-in in their 7 days, two for a lift) instead of redirecting. The only exception is the setting of « Poids » (0059): when the athlete hid their weight, the tab is not shown and `/prs/progress` redirects to `/prs`. That is a choice about privacy, and it wins over stable tabs. This replaces « It is not linked while no lift qualifies » of 0059, section 4.
3. **The bottom of « Records » keeps two buttons**: « Enregistrer un max », the primary one, and « Prévoir ».
4. **« Prévoir » opens the action sheet** (design system D53, owner, 2026-12-22), as « Nouvelle séance » did before 0052: an `h2`, the rows « Séance PR » (`/prs/session`) and « Renfo » (`/prs/renfo`), each with an icon and one line saying what it prepares, then « Annuler ». The sheet is an enhancement of a link (architecture rules 3 and 9): without the script, « Prévoir » goes to a page with the same two choices. Both rows go to pages that work without the script and offline as before, so the sheet needs no exception of its own.
5. The sheet comes back to the design system as it was removed (#704): its CSS, its section of `components/actions.md`, its specimen. Its use is now « Prévoir ».

The mockup (#971) settles the order of the rows, the texts of the empty state and of the page without script. The PR session, the Renfo and the form of a record do not change.

## Consequences

- One action less on the board, and « Progrès » and « Lifts » are one tap from each other.
- Planning a PR session or a Renfo from the board takes one more tap, the row of the sheet. « Quel type de séance ? » still offers both directly (0052).
- An athlete without any weigh-in sees a tab « Progrès » whose page explains how to fill it. Until then it shows no ratio, no weight and nothing about another athlete (0059).
- « Progrès » stays out of the copies kept on the phone (0059). Offline, its tab leads to the offline page, like any page that has no copy.

## Alternatives considered

- **Every button as a tab**, as first asked: tabs that start a form or a plan break what a tab promises, and the action bar would be empty.
- **The anchor bar of a session** across pages: it jumps within a page and sticks to its top; across pages it would mix two behaviours under one look.
- **Hiding « Progrès » while no lift qualifies**, as 0059 had it: the other tabs would move when it appears.
- **« Prévoir » going straight to « Quel type de séance ? »**: it offers WOD and Renfo Skill too, which do not belong to the PR section.

## Implementation

- #971: mockup of the tabs, the two buttons, the sheet open (phone, and a centred window from 800 px), the page without script, « Progrès » empty and filled, and the board with the weight hidden; it brings the sheet back to the design system. The owner merges it.
- #972: builds them, and brings `features.md` and `architecture.md` (the sheet among the enhancements) in step.
