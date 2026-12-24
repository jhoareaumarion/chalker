import { texts } from "./words";

/** The title of the section, at once: the rest comes with the data. */
export function Loading() {
  return (
    <div className="stack">
      <h1>{texts("Board.Title")}</h1>
    </div>
  );
}
