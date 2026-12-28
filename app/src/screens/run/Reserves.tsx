import { useId } from "react";
import { type RatedSet, runRatedSets } from "../../rules/run-progress";
import { runReserves } from "../../rules/run-screen";
import { runWords } from "../../run/words";
import { trainingTexts } from "../../texts/texts";
import type { RunScreenProps } from "./screen";
import { texts } from "./words";

type Press = RunScreenProps["press"];

/** The reps in reserve of the movements that just ended: on the rest that follows, or on the summary (ADR 0075). */
export function Reserves({ state: { plan, progress }, press }: Pick<RunScreenProps, "state" | "press">) {
  const rated = runRatedSets(plan, progress);
  // Alone on its rest, the movement is the one just done.
  const isNamed = rated.length > 1 || progress.screen === "end";
  return rated.map((set) => (
    <Reserve
      key={`${set.part}-${set.index}`}
      set={set}
      question={isNamed ? texts("Run.Reserve.Of", set.name) : texts("Run.Search.Question")}
      press={press}
    />
  ));
}

/** The numbers of « Ton ressenti »: a tap answers, a second one takes the answer back. */
function Reserve({ set, question, press }: { set: RatedSet; question: string; press: Press }) {
  const id = useId();
  const answer = (reserve: number | null) => press({ of: set, answer: reserve });
  return (
    <fieldset className="feel">
      <legend>
        {question} <span className="optional">{trainingTexts("Feel.Optional")}</span>
      </legend>
      <div className="feel-grid">
        {runReserves(runWords).map(({ reserve, text, label }) => (
          <div key={reserve} className="feel-item">
            <input
              type="radio"
              id={`${id}-${reserve}`}
              name={id}
              value={reserve}
              checked={reserve === set.reserve}
              onChange={() => answer(reserve)}
              onClick={() => reserve === set.reserve && answer(null)}
            />
            <label htmlFor={`${id}-${reserve}`} className="num">
              <span className="visually-hidden">{label}</span>
              <span aria-hidden="true">{text}</span>
            </label>
          </div>
        ))}
      </div>
      <p className="feel-ends small muted" aria-hidden="true">
        <span>{texts("Run.Reserve.Least")}</span>
        <span>{texts("Run.Reserve.Most")}</span>
      </p>
    </fieldset>
  );
}
