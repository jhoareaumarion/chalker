import { Fragment } from "react";
import { ChangedValue } from "../../components/ChangedValue";
import type { PartTextMarkedLine, PartTextWas } from "../../rules/part-text-differences";
import { sessionTexts } from "./words";

/** A line of a part, what it changes of its benchmark marked, then what was prescribed. */
export function MarkedLine({ line: { pieces, was } }: { line: PartTextMarkedLine }) {
  return (
    <>
      {pieces.map(({ text, changed }, at) => (
        // biome-ignore lint/suspicious/noArrayIndexKey: a piece is its place.
        <Fragment key={at}>{changed ? <ChangedValue value={text} /> : text}</Fragment>
      ))}
      {was.map((prescribed) => {
        const text = wasOf(prescribed);
        return (
          <Fragment key={text}>
            {" "}
            <ChangedValue was={text} />
          </Fragment>
        );
      })}
    </>
  );
}

const wasOf = (was: PartTextWas) =>
  was.key === "value"
    ? sessionTexts("Was.Value", was.value)
    : was.key === "sets"
      ? sessionTexts("Was.Sets", String(was.count))
      : sessionTexts("Was.One", was.movement);
