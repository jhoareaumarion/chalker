# Forms

Specimen: [`../specimens/forms.html`](../specimens/forms.html). Styles: section 3 of [`../css/chalker.css`](../css/chalker.css). How a form behaves as a whole is in [forms and validation](../patterns/forms-and-validation.md).

Native controls only (architecture rule 7): text inputs, the native date input, selects, textareas, radio buttons, checkboxes, the range input. No custom date picker, slider or script-driven combobox.

## Level slider

`.lv` holds a native `input.lv-range` and its scale (`.lv-scale`, one value per position, hidden from assistive technology); above them, an `output.lv-out` names the level. It stops on each level of a skill, position 0 being "not yet" (#15). The thumb and track take the skillset colour (`accent-color`); the rest of its look is the browser's.

- It must work without script: the scale carries the values, and the script only refreshes the output and `aria-valuetext` while dragging.
- `.lv-scale` lines up with the thumb: the input has 1rem of margin and each value is 3rem wide.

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
| `.input` | `input` of type text, date, search | 48 px tall, 18 px text (never less: iOS zooms under 16 px), 1 px grey outline, full width unless sized |
| `.select` | `select` | Native arrow and native list |
| `.textarea` | `textarea` | 120 px tall at least, resizable vertically; `.textarea-sm` 72 px for notes |
| `.input-num` | with `.input` | Centred, bold, tabular figures: reps, loads, minutes, seconds |
| `.input-w4`, `.input-w6` | with `.input` | 72 px (up to 3 digits) and 96 px at 320 px wide, 104 px from 360 px (a load, up to 6 characters) |

Numbers are text inputs with `inputmode="numeric"` (whole numbers) or `inputmode="decimal"` (loads), `autocomplete="off"` and a `maxlength`; never `type="number"` (ADR 0009). See [keyboards on a phone](#keyboards-on-a-phone).

### States

| State | Look | How it is set |
| --- | --- | --- |
| Default | Surface fill, 1 px grey outline | |
| Focus | Focus ring, also after a tap: it shows where typing goes | `:focus-visible` |
| Refused | 2 px danger outline, danger tint, and an `.error-msg` under the control | `aria-invalid="true"` and `aria-describedby` pointing to the message, both rendered by the server |
| Unavailable | Dashed outline in secondary ink, no fill | `disabled` |

There is no "valid" state and no validation while typing: the server decides after a submit.

**Error message** (`.error-msg`): a small warning icon and a sentence in danger colour, bold, 15 px. It replaces nothing: the hint stays. It says what is wrong and, when it helps, what is accepted or what the current value is ("La date ne peut pas être dans le futur. Aujourd'hui : 4 décembre 2026.").

## Keyboards on a phone

The keyboard a phone shows is part of the design. Each field asks for the right one:

| Field | Attributes |
| --- | --- |
| Reps, minutes, seconds, rounds, intervals | `type="text" inputmode="numeric" autocomplete="off"` and a `maxlength` |
| A load in kg (decimal comma) | `type="text" inputmode="decimal" autocomplete="off"` and a `maxlength` |
| A date | `type="date"` (the native picker), `max` set to today |
| A session title, a lift name | `type="text" autocomplete="off" autocapitalize="sentences"` and a `maxlength` |
| Notes, workout text | `textarea` with `autocapitalize="sentences"`; line breaks are kept |
| The lift filter | `type="search" autocomplete="off"`; the keyboard's search key submits the filter |

- Never `autofocus` on a phone page: it opens the keyboard over the page before the athlete has read it.
- No field asks for something the server already knows.
- The Return key of a single-line field submits the form it is in (implicit submission). In the session form that would press the form's *first* submit button, which is a structural button; see the README, open items for the architect.

## Number with a unit

`.with-unit`: the input, then the unit in `.unit` ("kg", "min", "s"). The unit is outside the field, so it is never typed or submitted. When the unit is in the label ("Charge (kg)" as a table header) it is not repeated.

## Duration

Which field, decided by what the athlete does (#777):

- **They choose a duration** (an AMRAP, a time cap, a rest, a movement in time): the tiles and the wheel.
- **They copy a time from a clock** (the score of a For Time): the time typed as digits. Never the wheel, which goes by 5 s.
- **A setting with a few values** (the countdown of the run): a `.seg`, one tap.
- **The long session form** keeps its typed fields, below. It is going to disappear: nothing new is made for it, and no new page uses them.

### Two fields, in the long form only

Always two fields in one fieldset, minutes then seconds, inside `.duration`: input, "min", a decorative colon (`.duration-sep`, `aria-hidden`), input, "s". Each input has an `aria-label` made of the legend and the unit ("Durée : minutes"). The hint gives the bounds.

### Duration tiles and wheel

For a duration the athlete chooses, as in the steps of a WOD Libre (#740): the usual values in one tap, any other on the wheel. Only on a short page: on a long one, a finger going down the page would stop on the wheel and change a value.

- **Tiles**: a `.seg.seg-values` with `.duration-tiles`, five minutes per row, or four times with `.duration-tiles-4`. The minutes offered (6, 8, 10, 12, 15, 16, 18, 20, 24, 30) divide by 2, 3, 4 or 5, the number of movements of most blocks.
- **Wheel**: `.wheel` holds one `.wheel-unit` per unit: a hidden input with the value, a `.wheel-col` and the unit. The script fills the column; `.is-on` marks the value in the band. Seconds go by 5.
- The columns share the whole width of the frame: one unit scrolls on all of it, two on a half each, with no dead area. A tap on a row chooses its value, beside the number too. The unit, beside the number, lets the gesture through.
- Scroll, tap a value, or use the keys: the column is a `role="spinbutton"` with its `aria-valuenow` and `aria-valuetext` (arrows: one step, Page up and Page down: five, Home and End: the bounds).
- The tiles and the wheel always show the same value. A value the wheel has and the tiles do not leaves no tile chosen.
- The duration of a done session (#906) is chosen there too, in minutes (1 to 240, tiles 30 to 90): on a page of its own, or as a step of the page that holds the rest (the run's summary, a correction), never under the rating, which sits on a long page.

### Wheel for a measurement

For the height and the weight of the athlete (#827): the same `.wheel`, always one column. Height: whole centimetres. Weight: by 0,1 kg, "74,5" in one row, not a column for the kilos and one for the tenths (owner, 2026-12-20).

- A weight is read on a scale, yet it is not typed like a time score: the wheel opens on the last weight, so the next one is a few notches away, and it goes by 0,1 kg, as most scales do.
- The first weight may be 200 notches away: only then, tiles (50 to 120, by tens) above the wheel bring it near.
- A wheel always shows a value. A measurement that can be left empty stays behind a closed `details.card.choice-group` that says "Ajouter" (the onboarding): opening it gives it a value, "Retirer" takes it back.
- A load stays a typed field.

### Time typed as digits

For a time read on a clock, to the second: the score of a For Time. One text input `.input-num.input-time` with a numeric keypad. Digits fill it from the right: 1342 reads 0:01, 0:13, 1:34, 13:42; erasing takes the last one away. Seconds above 59 are carried over on leaving the field (1:75 becomes 2:15). The hint gives an example.

## Fields side by side

`.inline-fields`: two or three short fields on a line, each a `.field` with its own label, wrapping when they do not fit ("Tours complets", "Reps en plus").

## Computed value

`.computed`: a dashed box with a label and a value in `output.score.score-md`, for something the server derives from other fields (the total duration of an EMOM). Dashed because it cannot be edited. The server render is always right; the script may only refresh it sooner (architecture rule 3).

## Segmented choice

`.seg`: a group of native radio buttons drawn as large equal segments, for two or three short, mutually exclusive options that deserve to be seen at once (Terminé / Cap atteint, 1RM / 3RM / 5RM). Each radio covers its whole segment, so the whole segment is the target; segments are 8 px apart, and wrap onto a new line rather than shrink under 88 px wide or under their longest word, which is never split across lines (#497; at 320 px, "Terminé / Cap atteint" may take two lines inside a form part).

```html
<fieldset class="field">
  <legend class="label">Résultat</legend>
  <div class="seg">
    <div class="seg-item"><input type="radio" id="oc-done" name="outcome" value="finished" checked /><label for="oc-done">Terminé</label></div>
    <div class="seg-item"><input type="radio" id="oc-cap" name="outcome" value="capped" /><label for="oc-cap">Cap atteint</label></div>
  </div>
</fieldset>
```

- Checked: inverted, with a tick drawn before the label. The label is bold in every state and the tick's room is reserved (hidden) when unchecked, so checking a segment never changes its size nor wraps its label differently (#497).
- Pressed: the pressed fill, on an unchecked segment.
- Focus: the ring is on the label of the focused radio. Arrow keys move the choice, as for any radio group.
- Unavailable option: dashed, struck through, and a hint under the group says why ("« Cap atteint » est possible seulement si un time cap est renseigné.").
- More than three options, or long labels: use a `.select`.

## Conditional fields

Fields that depend on a choice are shown without script. The wrapper takes `.cond`; the two radios take `.opt-a` and `.opt-b`; a block that belongs to one option takes `.if-a` or `.if-b`. A browser without `:has()` shows every block, which is still a correct form.

- Two options at most per `.cond`.
- The server ignores the value of a block whose option is not chosen.
- The hidden block is removed from display, so it is also out of the focus order.

## Part type

The type of a session part (#78) is a segmented choice of six radios in `.seg.seg-types`: a grid of three on a phone, one row from 35rem. The part takes `.part-typed`, and each radio takes `.t-amrap`, `.t-fortime`, `.t-emom`, `.t-strength`, `.t-accessory` or `.t-free`. A part that is a rest has a seventh, `.t-rest`, which no other part is offered (#747). The page holds the fields of every type, and CSS shows those of the checked type, so choosing a type needs no round trip:

- `.if-amrap`, `.if-fortime`, `.if-emom`, `.if-strength`, `.if-free` or `.if-rest`: one type.
- `.if-blocked`: For Time and Renfo, the two types made of blocks of rounds (#746).
- `.if-scored`: AMRAP, For Time and EMOM.
- `.if-text`: every type but Strength and the rest. The WOD or description field is shared, so its text survives a change of type; its label and hint are two spans with `.if-scored` and `.if-free`.
- `.if-untyped`: the hint shown while no type is chosen. A new part has none.

The server reads only the fields of the posted type. A browser without `:has()` shows every block.

## Checkbox and plain radio

`label.check` wrapping the native control and its text: a 24 px native checkbox or radio, in a 48 px row; the whole row is the target and shows the pressed fill. For an on/off setting, or a choice among options too long for segments. Used by the choice groups of the movement picker (#60).

Unavailable: dimmed and struck through, `disabled` on the input.

## Filter

`form.filter` with `role="search"`: one `.field` with a search input, and, 8 px after it, an icon button whose name is "Filtrer". The list under it comes from the server. A status line (`role="status"`) says how many items match and offers "Effacer le filtre".

## Choice groups

For a long catalogue the athlete picks several items from, sorted into groups: the movement picker of a part (#60). `.choice-groups` holds one native `details.choice-group` per group. Its `summary` shows a chevron (`.choice-group-chev`, turned down when open), the group name and, at the right, how many items it holds (`.choice-group-count`). Inside, a `ul` of `label.check` checkboxes. No script: opening a group is the browser's own behaviour, and the summary is a 56 px target.

- Browsing: every group is closed, so the whole catalogue fits on one screen.
- Searching: a filter (above) sits over the groups. The server returns only the groups with a match, opened, each showing only the matches and the count of matches.
- An item that is already in the part stays in its group and can be ticked again, which adds it on one more line; its name is followed by "· déjà dans la partie" (`.muted .small`).
- Inside a larger form, the filter is not a form of its own (forms cannot nest): it is a `div.filter role="search"` whose button submits the enclosing form with `formaction`, like every structural button of the session form.

## Error summary

`.alert.alert-error.error-summary` at the top of a refused form: see [status](status.md#error-summary) and [forms and validation](../patterns/forms-and-validation.md).

## Effort of a session (#391)

`fieldset.rpe`: ten radios in `.rpe-grid`, two rows of five, each label coloured by its class `.rpe-1` (green) to `.rpe-10` (dark red). Under it, the sentence of the chosen value (`.rpe-say-n`, shown by `:has()`), an "Effacer la note" radio when a rating exists, and the whole scale in `.rpe-scale`. Nothing is preselected. On a card, the control folds under a violet button (`.rpe-ask`, `.btn-rpe`); a rated session shows `.rpe-chip` with the number and the words (ADR [0037](../../../explanation/adr/0037-session-rpe.md)).

## Scales before a session (#1256)

`fieldset.feel` (`.feel-6` for the seven numbers of the soreness): radios in `.feel-grid`, six then five across for 0 to 10, seven across for 0 to 6, at least 48 px high, all in one neutral colour: no answer is good or bad. `.feel-ends` says what the two ends mean. Under it, the words of the chosen number (`.feel-say[data-v]`, shown by `:has()`), with the drawing `.feel-fig` for the fatigue, then an "Effacer ma réponse" radio once something is chosen, and the whole scale in `details.feel-all` with its authors. Nothing is preselected.

`p.feel-line` recalls the answers on one line, with a small button to change them; a question left out is not written, and "Ressenti non noté" stands for both. The words, the drawings and the two scales are those of ADR [0070](../../../explanation/adr/0070-good-to-know-before-the-session.md) section 3: they do not change once athletes have answered.
