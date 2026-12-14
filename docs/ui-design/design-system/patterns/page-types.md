# Page types

Specimen: [`../specimens/navigation.html`](../specimens/navigation.html). Components: [navigation](../components/navigation.md), [actions](../components/actions.md).

Every screen is a complete page with its own URL (architecture rule 1). There are three types of page, and a screen is exactly one of them.

## Browse page

For looking and choosing: home, the list of sessions, a session's detail, the PR board, the lift catalogue, a lift's history, the skill tree, a skill, the profile.

- Main navigation: a tab bar at the bottom on a phone, with no wordmark bar; from 800 px, in the top bar next to the wordmark.
- The area the page belongs to is current in the navigation, at any depth.
- A page below the top of its area starts with a back text link to its parent list.
- If the page has one main thing to do, it is a primary button in an action bar just above the tab bar, in the thumb zone ("Nouvelle séance" on the list of sessions, "Enregistrer un max" on the PR board), whatever the length of the page. Never at the top. Other actions are secondary buttons in the content, stacked at full width at the end of the block they act on; a destructive entry ("Supprimer") comes last.
- On first use, the button of the empty state is the primary action and the page has no action bar.
- A small form may live on a browse page when it is the natural next step and has one or two fields: marking an available skill on its own page, adding a lift under the catalogue. It is a card with its own submit button, not an action bar.

### Settings menu

When a browse page would stack several independent settings forms (the profile), it becomes a menu instead:

- Rows in a `ul.list`, grouped under an `h2` by what they act on ("Réglages", "Cet appareil", "Application"). A group may have one row.
- A row is the name of the subject, its **current values on a second line**, and `i-chevron`. The athlete checks a setting without opening it.
- Each row leads to its own page. Each of these pages is a browse page: it keeps the main navigation, and its `h1` sits in a `.back-title` behind a back button to the menu. A settings form has one "Enregistrer" in the action bar above the tab bar; after saving, the athlete lands on the menu with the feedback alert. Going back without saving drops the change, which is one tap to redo, so there is no "Annuler" and no confirmation.
- The menu itself has no form, except sign-out, and no primary button.
- A row that cannot be used here (notifications not set up, bug reports off) is not shown.

## Focused-task page

For doing one thing that has a clear end: creating or editing a session, recording or editing a max, and every confirmation.

- The main navigation, as on a browse page. No bar of its own on top.
- The `h1` sits in a `.back-title`: a back button named "Retour" leads to where the athlete came from and changes nothing. What was typed and not sent is lost.
- The `h1` names the task ("Nouvelle séance") or asks the question ("Supprimer cette séance ?").
- One form. Its submit button is the primary button in the action bar, full width, stuck to the bottom of the screen, within reach of the thumb.
- On a confirmation the action bar stacks "Annuler" (ghost) above the confirm button; the confirm is at the bottom, nearest the thumb.
- "Annuler" goes back to where the athlete came from and changes nothing. It is a link, not a submit.
- After a successful submit the athlete lands on a browse page that shows the result, with a feedback alert: see [confirmation and feedback](confirmation-and-feedback.md).

There is no separate top bar for a task: it looked like another application, and the back button beside the title does the same job (owner's request).

## Public page

For when there is no signed-in athlete to show anything to: access denied, sign-in unavailable, page not found, error.

- Top bar with the wordmark only. No navigation, no name, no data.
- A short `h1` that says what happened, one or two sentences, and one full-width primary button for the way out ("Se déconnecter", "Réessayer", "Retour à l'accueil").
- Specimens of the not-found and error pages: [`../specimens/page-error.html`](../specimens/page-error.html).

## Choosing

| The screen… | Type |
| --- | --- |
| shows data and links to more | Browse |
| has a form with more than two fields, or any form whose loss would hurt | Focused task |
| asks "are you sure?" | Focused task |
| can be reached without a session, or after access was refused | Public |

## The flow between them

```mermaid
flowchart LR
  B[Browse page] -- primary button --> T[Focused task]
  T -- Annuler --> B
  T -- submit, accepted --> R[Browse page with feedback]
  T -- submit, refused --> T2[Same task, error summary]
  T2 -- submit, accepted --> R
  B -- Supprimer --> C[Confirmation, a focused task]
  C -- Annuler --> B
  C -- confirm --> L[Parent list]
```

## One primary action

A page has at most one `.btn-primary`. If two things compete, one of them is the reason the page exists and the other is a secondary button or a link. Confirmations of destructive actions have no primary button: the confirm is `.btn-danger-solid`.
