// What C# does with a text where JavaScript does otherwise. The orders are for `sort`: below 0, 0 or above 0.

/** `StringComparer.Ordinal`; also the order of ids, days, times, and instants in UTC. */
export const compareText = (a: string, b: string) => (a < b ? -1 : a > b ? 1 : 0);

const french = new Intl.Collator("fr");

/** `StringComparer.CurrentCulture`, for names on a screen: accents, then capitals, only break a tie. */
export const compareFrench = (a: string, b: string) => french.compare(a, b);

// The spaces of C#. JavaScript's own trim and \s leave U+0085 and take U+FEFF.
const SPACE = "[\\t-\\r \\u0085\\u00a0\\u1680\\u2000-\\u200a\\u2028\\u2029\\u202f\\u205f\\u3000]+";
const ENDS = new RegExp(`^${SPACE}|${SPACE}$`, "g");

/** `text.Trim()`. A text is blank, `string.IsNullOrWhiteSpace`, when this is empty. */
export const trim = (text: string) => text.replace(ENDS, "");

/** `text.ToLowerInvariant()`: letter by letter, where JavaScript looks at the word (a final sigma) or makes two of one. */
export const toLowerInvariant = (text: string) =>
  Array.from(text, (letter) => {
    const lower = letter.toLowerCase();
    return lower.length > letter.length ? letter : lower;
  }).join("");
