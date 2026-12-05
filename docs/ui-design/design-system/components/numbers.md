# Numbers

Specimen: [`../specimens/text-and-numbers.html`](../specimens/text-and-numbers.html#s-num). Styles: section 3 of [`../css/chalker.css`](../css/chalker.css). Sizes: [typography](../foundations/typography.md#sizes). Formats: [voice and copy](../content/voice-and-copy.md#numbers-and-units).

**Numbers are the content.** A score or a load is the largest text of its block, in the condensed display face, in tabular figures. The athlete should be able to read it from arm's length.

| Class | Size | Use |
| --- | --- | --- |
| `.score` | 36 px | The result of a part on the session detail ("5+12", "8:42", "6/10"); the record inside the PR alert |
| `.score .score-md` | 24 px | A value computed in a form (`output`, the EMOM total) |
| `.score-unit` | 55 % of the number | The unit or the words after a score: "kg", "intervalles @ 60 kg" |
| `.pr-cell-load` | 20 px | A load in a cell of the PR board; its `small` holds "kg" |
| `.record-load` | 24 px; 30 px on the current PR | A load in a lift's history |
| `.count` | 22 px | A count next to a heading or in a tile: "3/6", "9 lifts suivis" |
| `.count .count-xl` | 36 px | The total progress on the skills page: "13/27" |
| `.gain` | 15 px, body face, bold | The difference with the previous PR: "+2,5 kg", or "premier record" |
| `.big-code` | 72 px | The status code of an error page; decorative |
| `.num` | inherits | Tabular figures on any other text that holds numbers to compare: dates in a list, "Séances 1 à 20 sur 47" |

## Rules

- **One big number per block.** A card or a part has one `.score` or one load that dominates. Two numbers of the same size compete; make one of them a `.gain`, a tag or secondary text.
- **The unit follows the number, smaller, on the same line.** It never wraps alone to the next line: number and unit are joined by a no-break space, and the load classes do not wrap.
- **A score is shown the way an athlete would say it**, not as a sentence: "5+12", "8:42", "6/10 intervalles @ 60 kg". The level is a tag next to it, not part of the number.
- **No number is shown by colour.** A gain is "+2,5 kg" in ink, not green.
- **Missing is a dash, said aloud as words**: a PR cell without a record shows "-" with a hidden "aucun record".
- Scores and loads are never truncated or rounded for display. If a number does not fit, the layout is wrong, not the number.
