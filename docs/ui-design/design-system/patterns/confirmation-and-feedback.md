# Confirmation and feedback

Specimens: [`../specimens/status.html`](../specimens/status.html), [`../specimens/actions.html`](../specimens/actions.html#s-dialog), [`../specimens/page-error.html`](../specimens/page-error.html). Components: [status](../components/status.md), [actions](../components/actions.md).

## Confirmation

Asked before an action that destroys something or goes against the app's own advice, and only then: deleting a session, deleting a record, removing an achievement, marking a locked skill. Saving, adding and editing are never confirmed.

A confirmation is a focused-task page (architecture rule 9):

1. `h1`: the question, naming the action and the thing ("Supprimer cette séance ?", "Retirer Toes-to-bar de tes skills acquis ?").
2. A card that shows the thing concerned (date, title, what it contains), so the athlete can check it is the right one.
3. A warning alert with the consequence: what is lost, whether it can be undone, and what does not change ("Tes PRs ne changent pas.").
4. An action bar: "Annuler" as a ghost button, then the confirm button, stacked on a phone so that the confirm is at the bottom, nearest the thumb. For a destructive action the confirm is `.btn-danger-solid` and repeats the verb ("Supprimer"). For a non-destructive one (marking a locked skill) it is a primary button ("Marquer quand même").

Rules:

- "Annuler" returns to the page the athlete came from and changes nothing.
- The back button beside the title and the action bar's "Annuler" do the same thing.
- If the confirmation needs data (the date and note of a skill marked while locked), it carries the values already typed; the athlete does not type them twice.
- The first-party script may show the same question in a native dialog instead of navigating. The words and the buttons are the same.
- There is no "undo" after the fact, so the confirmation must be honest about what is final.

## Feedback after an action

After a submit is accepted, the athlete lands on the browse page where the result is visible, with one alert at the top that says what happened. The alert has `role="status"`.

| What happened | Lands on | Alert |
| --- | --- | --- |
| Session created or edited | The session's card in the list | None: the card is the confirmation |
| Session deleted | The list of sessions | None is drawn today; see the README, open items |
| Record saved, and it is the new current PR | The lift page, on the tab of that rep-max | `.alert-pr`: "Nouveau PR !", the record, the gain over the previous PR or "C'est ton premier 1RM enregistré sur ce lift." |
| Record saved, not the current PR | Same | `.alert` (information): what was saved, and what the current PR remains |
| Record saved with a past date, and it was the PR on that day | Same | `.alert` (information): the same, plus that it appears as "Ancien PR" |
| Lift added to the catalogue | The new lift's page | `.alert-success` |
| Skill marked as achieved | The skill page | `.alert-success`, naming the skills that became available |

Choosing the alert:

- **Accent** (`.alert-pr`): a new current PR. Nothing else.
- **Success**: something new exists and the athlete may want to act on it next.
- **Information**: the save worked but the result may differ from what the athlete expects.
- **None**: when the page itself plainly shows the result.

Feedback says what was done in the past tense, with the values ("Record enregistré : 5RM à 85 kg."), never a bare "Enregistré !". It does not thank or congratulate, with one exception: "Nouveau PR !".

## Refusal

A refused form is not feedback after an action: nothing happened. See [forms and validation](forms-and-validation.md). A refused action that is not a form field problem (adding a lift that already exists) is shown as a field error on the field that caused it, with the fact ("« Back squat » existe déjà dans le catalogue."), and a link to the existing thing when there is one.

## Waiting

- A page load or a form post: the browser's own indication. Nothing is drawn.
- An htmx request: the pressed button is busy. Nothing else moves.
- There are no skeleton screens, spinners over content, progress toasts or optimistic updates (architecture rule 2).

## When something is wrong with the app, not the input

Public pages, wordmark only, no data: see [page types](page-types.md#public-page).

| Page | `h1` | Text | Way out |
| --- | --- | --- | --- |
| Access denied (403) | "Tu n'as pas accès à Chalker" | Why, and whom to contact | "Se déconnecter" |
| Sign-in unavailable | "Connexion indisponible" | That the athlete's data is untouched; try later | "Réessayer" |
| Not found (404) | "Page introuvable" | "Cette page n'existe pas, ou elle n'existe plus. Vérifie l'adresse, ou repars de l'accueil." | "Retour à l'accueil" |
| Error | "Quelque chose s'est mal passé" | That it is not the athlete's doing; that what was already saved is untouched and what was being typed may not have been saved; try again | "Réessayer", "Retour à l'accueil" |

- The not-found page is also what an athlete gets for an address that belongs to someone else's data. It must say nothing more than "not found".
- An error page never shows a technical message, a stack trace or an identifier the athlete cannot use.
- The 403 and 404 pages show their code as a large decorative number, hidden from assistive technology. The error page shows a warning icon instead: a number would not help.
