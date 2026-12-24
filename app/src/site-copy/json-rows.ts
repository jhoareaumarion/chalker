/** The answer ended before its JSON did: the connection was cut, or the site stopped in the middle. */
export class CutError extends Error {}

export interface JsonRow {
  /** The property of the document. */
  readonly name: string;
  /** "list" when an array begins, then "row" for each of its elements; "value" for any other property. */
  readonly kind: "value" | "list" | "row";
  readonly value: unknown;
}

/**
 * Reads a JSON object of any size as its text arrives, one property at a time, and an array of it one element at a
 * time: only one element is held in memory. The next piece is asked for once the rows of this one are dealt with.
 * Throws a SyntaxError on what is not such a document, and a CutError when it does not end.
 */
export async function* jsonRows(pieces: AsyncIterable<string>): AsyncGenerator<JsonRow> {
  let text = "";
  let at = 0; // what is before is read
  let from = 0; // where the element begins
  let name = "";
  let depth = 0; // 1 in the document, 2 in one of its arrays
  let inString = false;
  let inList = false;
  let ended = false;
  const parse = (end: number) => {
    const value: unknown = JSON.parse(text.slice(from, end));
    from = end + 1;
    return value;
  };

  for await (const piece of pieces) {
    text = text.slice(from) + piece;
    at -= from;
    from = 0;
    while (at < text.length) {
      if (ended) {
        if (/\S/.test(text.slice(at))) throw new SyntaxError("Something follows the document");
        at = from = text.length;
        break;
      }
      const marks = inString ? /["\\]/g : /["{}[\],:]/g;
      marks.lastIndex = at;
      const found = marks.exec(text)?.index ?? text.length;
      if (depth === 0 && /\S/.test(text.slice(at, found))) throw new SyntaxError("The answer is not a document");
      const mark = text[found];
      if (mark === "\\") {
        // With the character after it, which may come with the next piece.
        if (found + 1 === text.length) {
          at = found;
          break;
        }
        at = found + 2;
        continue;
      }
      at = Math.min(found + 1, text.length);
      if (mark === '"') {
        inString = !inString;
      } else if (depth === 0) {
        if (mark === undefined) break;
        if (mark !== "{") throw new SyntaxError("The answer is not a document");
        depth = 1;
        from = at;
      } else if (mark === ":" && depth === 1) {
        name = String(parse(found));
      } else if (mark === "[" && depth === 1) {
        if (text.slice(from, found).trim() !== "") throw new SyntaxError("An array follows something");
        inList = true;
        depth = 2;
        from = at;
        yield { name, kind: "list", value: null };
      } else if (mark === "{" || mark === "[") {
        depth++;
      } else if (mark === "," || mark === "}" || mark === "]") {
        const level = inList ? 2 : 1;
        if (depth === level) {
          // Empty after an array, or for one without elements.
          if (text.slice(from, found).trim() !== "")
            yield { name, kind: inList ? "row" : "value", value: parse(found) };
          else from = at;
        }
        if (mark !== ",") {
          depth--;
          if (depth === 1) inList = false;
          if (depth === 0) ended = true;
        }
      }
    }
  }
  if (!ended) throw new CutError("The answer was cut");
}
