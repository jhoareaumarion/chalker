# Status and feedback

Specimen: [`../specimens/status.html`](../specimens/status.html). Styles: sections 3 and 4 of [`../css/chalker.css`](../css/chalker.css). When each message appears: [confirmation and feedback](../patterns/confirmation-and-feedback.md).

## Tag

`.tag`: a small label, 13 px semibold, sentence case, in a 1 px outline with 6 px corners. It never wraps. A tag states a fact about the thing it sits on; it is not a control.

| Class | Look | Says |
| --- | --- | --- |
| `.tag .tag-pr` | Accent fill, star icon | "PR actuel" |
| `.tag .tag-pr-past` | Solid outline | "Ancien PR" |
| `.tag .tag-start` | No box, sprout icon | The starting base of a lift with neither a PR nor an estimate, beside `.tag-pr` (the PR) and a plain `.tag` with « ≈ » (an estimate). The kind is named in `.visually-hidden` text, and a legend explains the three signs |
| `.tag .tag-error` | Danger tint, warning icon | "À corriger", in the bar of a form part with a refused field |

Rules: no tag for a default that needs no saying. No new colour for a new tag: a new tag is outlined unless it is one of the meanings above.

## Alert

`.alert`: a tinted block with a 1 px border in its kind's colour, an icon, and a body that is either one paragraph (`p.alert-body`) or a `div.alert-body` with a bold `.alert-title` and more.

| Class | Tint, border, icon | Use | Role |
| --- | --- | --- | --- |
| `.alert` | Information; `i-info` | A neutral fact or explanation; a save that changed nothing notable ("Record enregistré : … Ce n'est pas ton PR actuel …") | `status` when it reports a save |
| `.alert .alert-success` | Success; `i-check` | Something was saved or done | `status` |
| `.alert .alert-warn` | Warning; `i-warn`, or `i-lock` for a locked skill | A consequence to read before acting: a deletion is final, prerequisites are missing | none: it is part of the page |
| `.alert .alert-error` | Danger; `i-warn` | The action was refused | `alert` |
| `.alert .alert-pr` | Accent fill, dark-gold edge; `i-check` | A new personal record | `status` |

- An alert sits where it applies: feedback at the top of the page the athlete lands on; a warning just above the action it is about.
- The text is in `--ink` in every variant (on the accent, `--on-accent`); secondary grey is not used inside an alert.
- **The PR alert is the one moment of celebration in the interface.** It is the only alert filled with the accent, and it shows the record as a `.score`. It is used for a new current PR and for nothing else.
- Alerts do not close and do not disappear by themselves. They are gone on the next page load.
- At most one feedback alert per page.

## Error summary

`.alert.alert-error.error-summary`, first thing inside a refused form, under the `h1`.

- `role="alert"`, `tabindex="-1"`, named by its title with `aria-labelledby`; it receives focus when the page loads.
- Title: what was not saved and how many points to fix ("La séance n'a pas été enregistrée : 4 points à corriger"; "1 point à corriger" in the singular).
- Then one link per problem, in the order of the form, each going to its field and starting with where it is (each link 48 px tall) ("Partie 3 : le temps dépasse le time cap").
- The same message also appears next to each field. The summary is an addition, never a replacement.

## Skill state

Five states, each with a badge and a word.

| State | Badge | Word |
| --- | --- | --- |
| Achieved | `.state-badge.is-achieved`: filled disc, `i-check` | "Acquis" |
| In progress | `.state-badge.is-progress`: thick ring on a tint of the skillset, the best set (`.lv-num`) | "En progrès" |
| First rep | `.state-badge.is-first`: thick ring, the best set (`.lv-num`) | "1re rep" ("1er palier", "1er mètre", "1re montée" for a hold, a walk, a climb) |
| Available | `.state-badge.is-available`: outlined disc, `i-target` | "Disponible" |
| Locked | `.state-badge.is-locked`: dashed disc in secondary ink, `i-lock` | "Verrouillé" |

- `.state-badge`: a 32 px disc with an 18 px icon and a 1 px outline. It is decoration next to the word. Where a heading already says the state, the word is visually hidden; in the other lists the word is at the end of the row.
- `.state` with the same `is-` class: the word, 15 px bold, optionally preceded by the badge. `.state.is-locked` is in secondary ink.
- `ul.legend`: the five states with their badges, shown once above a list or a tree of skills.
- The same five looks are used for the nodes of the skill tree: see [domain blocks](domain.md#skill-tree).

## Progress bar

`progress.progress-bar`: the native element, 8 px tall, a track in the hairline colour, filled in ink, no outline. Always next to its numbers as a `.count` ("13/27"), and with an `aria-label` that says them in words ("13 skills acquis sur 27"). The fill is ink, not the accent: progress is a fact, not a call to action.

## Busy

The busy state belongs to the button that sent the request: see [actions](actions.md#states). There is no page-level spinner, no skeleton and no toast.
