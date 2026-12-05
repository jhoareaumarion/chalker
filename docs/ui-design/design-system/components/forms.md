# Forms

Specimen: [`../specimens/forms.html`](../specimens/forms.html). Styles: section 3 of [`../css/chalker.css`](../css/chalker.css). How a form behaves as a whole is in [forms and validation](../patterns/forms-and-validation.md).

Native controls only (architecture rule 7): text inputs, the native date input, selects, textareas, radio buttons, checkboxes. No custom date picker, slider or script-driven combobox.

## Field

`.field` wraps one control with its label, hint and error message, in that order.

```html
<div class="field">
  <label for="title">Titre <span class="optional">(facultatif)</span></label>
  <input class="input" type="text" id="title" name="title" maxlength="100" autocomplete="off" aria-describedby="title-hint" />
  <p class="hint" id="title-hint">…</p>
</div>
```

- **Label**: always visible, above the control, bold, sentence case, no colon. `.field > label` and `.label` (for a `legend`) look the same.
- **Optional, not required, is marked**: most fields are required, so the exception carries "(facultatif)" in `.optional`. There is no asterisk.
- **Hint** (`.hint`): one short line under the control, for the format or the bounds ("De 0:01 à 120:00."). Tied with `aria-describedby`. A hint says what is accepted; it does not repeat the label.
- **No placeholder text.** Nothing is conveyed by a placeholder: it vanishes on typing and is read inconsistently. Examples go in the hint ("Exemple : …").
- **Groups**: several controls that answer one question (a duration, a score, a segmented choice) are a `<fieldset class="field">` with `<legend class="label">`.

## Controls

| Class | Element | Notes |
| --- | --- | --- |
| `.input` | `input` of type text, date, search | 48 px tall, 18 px text, full width unless sized |
| `.select` | `select` | Native arrow and native list |
| `.textarea` | `textarea` | 120 px tall at least, resizable vertically; `.textarea-sm` 72 px for notes |
| `.input-num` | with `.input` | Centred, bold, tabular figures: reps, loads, minutes, seconds |
| `.input-w4`, `.input-w6` | with `.input` | 72 px (up to 3 digits) and 104 px (a load, up to 6 characters); 96 px under 360 px wide |

Numbers are text inputs with `inputmode="numeric"` (whole numbers) or `inputmode="decimal"` (loads), `autocomplete="off"` and a `maxlength`; never `type="number"` (ADR 0009).

### States

| State | Look | How it is set |
| --- | --- | --- |
| Default | Surface fill, 2 px ink outline | |
| Focus | Focus ring | `:focus-visible` |
| Refused | 3 px danger outline, danger tint, and an `.error-msg` under the control | `aria-invalid="true"` and `aria-describedby` pointing to the message, both rendered by the server |
| Unavailable | Dashed outline in secondary ink, no fill | `disabled` |

There is no "valid" state and no validation while typing: the server decides after a submit.

**Error message** (`.error-msg`): a small warning icon and a sentence in danger colour, bold, 15 px. It replaces nothing: the hint stays. It says what is wrong and, when it helps, what is accepted or what the current value is ("La date ne peut pas être dans le futur. Aujourd'hui : 4 décembre 2026.").

## Number with a unit

`.with-unit`: the input, then the unit in `.unit` ("kg", "min", "s"). The unit is outside the field, so it is never typed or submitted. When the unit is in the label ("Charge (kg)" as a table header) it is not repeated.

## Duration

Always two fields in one fieldset, minutes then seconds, inside `.duration`: input, "min", a decorative colon (`.duration-sep`, `aria-hidden`), input, "s". Each input has an `aria-label` made of the legend and the unit ("Durée : minutes"). The hint gives the bounds.

## Fields side by side

`.inline-fields`: two or three short fields on a line, each a `.field` with its own label, wrapping when they do not fit ("Tours complets", "Reps en plus").

## Computed value

`.computed`: a dashed box with a label and a value in `output.score.score-md`, for something the server derives from other fields (the total duration of an EMOM). Dashed because it cannot be edited. The server render is always right; the script may only refresh it sooner (architecture rule 3).

## Segmented choice

`.seg`: a group of native radio buttons drawn as large equal segments, for two or three short, mutually exclusive options that deserve to be seen at once (Rx / Scaled, Terminé / Cap atteint, 1RM / 3RM / 5RM).

```html
<fieldset class="field">
  <legend class="label">Niveau</legend>
  <div class="seg">
    <div class="seg-item"><input type="radio" id="lv-rx" name="level" value="rx" checked /><label for="lv-rx">Rx</label></div>
    <div class="seg-item"><input type="radio" id="lv-sc" name="level" value="scaled" /><label for="lv-sc">Scaled</label></div>
  </div>
</fieldset>
```

- Checked: inverted, with a tick drawn before the label.
- Focus: the ring is on the label of the focused radio. Arrow keys move the choice, as for any radio group.
- Unavailable option: dashed, struck through, and a hint under the group says why ("« Cap atteint » est possible seulement si un time cap est renseigné.").
- More than three options, or long labels: use a `.select`.

## Conditional fields

Fields that depend on a choice are shown without script. The wrapper takes `.cond`; the two radios take `.opt-a` and `.opt-b`; a block that belongs to one option takes `.if-a` or `.if-b`. A browser without `:has()` shows every block, which is still a correct form.

- Two options at most per `.cond`.
- The server ignores the value of a block whose option is not chosen.
- The hidden block is removed from display, so it is also out of the focus order.

## Checkbox and plain radio

`label.check` wrapping the native control and its text: a 24 px native checkbox or radio, in a 48 px row; the whole row is the target. For an on/off setting, or a choice among options too long for segments. No screen of version 1 uses one yet.

Unavailable: dimmed and struck through, `disabled` on the input.

## Filter

`form.filter` with `role="search"`: one `.field` with a search input, and an icon button whose name is "Filtrer". The list under it comes from the server. A status line (`role="status"`) says how many items match and offers "Effacer le filtre".

## Error summary

`.alert.alert-error.error-summary` at the top of a refused form: see [status](status.md#error-summary) and [forms and validation](../patterns/forms-and-validation.md).
