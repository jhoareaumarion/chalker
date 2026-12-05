# Forms and validation

Specimen: [`../specimens/forms.html`](../specimens/forms.html). Components: [forms](../components/forms.md), [status](../components/status.md#error-summary).

The constraints come from the architecture (rules 2, 3, 7, 8, 10): the server is the source, validation is shown after a submit, and everything works without script.

## Laying out a form

- One column. Fields in the order the athlete thinks of them: when (date), what, result, notes.
- The `h1` is the first thing inside the form, then the error summary if the form was refused, then the fields in a `.stack-lg`, with related fields grouped in a `section.stack` or a `fieldset`.
- Short numeric fields are sized to their content and may sit side by side; text fields are full width.
- The submit button is in the action bar on a focused task, or the last element of the card for a small form on a browse page.
- Dates are pre-filled with today. Fields the athlete will usually not change still show their value.
- Every field that can be skipped says "(facultatif)". Nothing else is marked.
- A form carries `novalidate`, so the browser does not show its own messages over the server's; `max` on a date input only greys out future days in the native picker.

## The server validates

There is no validation while typing and none before submit.

```mermaid
flowchart TD
  A[Athlete submits] --> B{Server accepts?}
  B -- yes --> C[Redirect to the result page with a feedback alert]
  B -- no --> D[Same form, everything typed is kept]
  D --> E[Error summary on top, focused]
  D --> F[Each refused field: aria-invalid, thick danger outline, message]
  D --> G[Each part with a refused field: danger outline, À corriger tag]
  E --> A
```

When a form is refused:

1. **Nothing typed is lost.** The form comes back with every value as submitted, including the refused ones.
2. **Error summary** at the top: what was not saved, how many points, one link per problem.
3. **Each refused field** shows its message under it, tied by `aria-describedby`, with `aria-invalid="true"`.
4. **In the session form, each part with a problem** gets `.is-invalid` and an "À corriger" tag in its bar.
5. The page title in the browser tab is unchanged; the summary carries the news.

A rule that involves two fields (a time over its cap) puts the message on the field the athlete most likely needs to change, and names both values ("Le temps (18:42) dépasse le time cap (15:00). Corrige le temps ou le cap, ou choisis « Cap atteint ».").

How messages are worded: [voice and copy](../content/voice-and-copy.md#error-messages).

## Round trips inside a form

The session form is one form (architecture rule 10). Add a part, remove a part, move a part, change a type, add or remove a set are submit buttons of that form: each returns the whole form, re-rendered, with everything typed kept and nothing validated or saved.

- These structural buttons are secondary or icon buttons, never primary. Only "Enregistrer" validates and saves.
- After a structural round trip the page should show the place that changed: the server returns the form with a fragment to the affected part (`#partie-3`). With htmx only the form region is replaced and the scroll position stays.
- A structural button that does not apply is rendered unavailable, in place.

## Depending fields

- A field that depends on a two-way choice is shown or hidden by CSS alone (`.cond`); the server ignores the value of the hidden branch.
- An option that cannot be chosen yet (Cap atteint without a cap) is rendered unavailable with a hint that says what would make it available. The server cannot know what was typed since the last round trip, so the first-party script may enable it sooner; without script the athlete saves and is told.
- A value the server computes from other fields is shown in a `.computed` box. It is exact after a round trip; the script may refresh it while typing.

## With htmx

htmx replaces a region with the HTML the server returns; it never changes what the page looks like when it arrives.

- The pressed button shows the busy state and is disabled until the response arrives.
- The region that is replaced is the form, or the part of the page the form affects, never the whole `body`.
- Feedback that arrives in a replaced region uses the same alerts with the same roles, so it is announced.
- A response to a signed-out browser is a 401 and the script reloads the page (ADR 0002); there is nothing to design.

## What a form never does

- Validate on blur or on input, or disable its submit button until "valid".
- Show a message in a browser bubble, a toast or a dialog.
- Clear a field because another one was refused.
- Ask for the same thing twice, or ask for something the server already knows.
- Depend on a placeholder, a custom control, or script to be usable.
