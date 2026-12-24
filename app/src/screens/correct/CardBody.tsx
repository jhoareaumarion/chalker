import { FigurePictogram } from "../../components/FigurePictogram";
import { LiftHead } from "../../components/LiftHead";
import { MovementLine } from "../../components/MovementLine";
import type { StepsPart } from "../../rules/session-steps";
import { type StepsCardBlock, stepsCardOf } from "../../rules/steps-card";
import { cardWords, correctTexts } from "./words";

/** What a part holds, on its card (`bodyOf` of steps-edit.js). */
export function CardBody({ part }: { part: StepsPart }) {
  return stepsCardOf(part, cardWords).map((block, at) => (
    // biome-ignore lint/suspicious/noArrayIndexKey: two blocks may be the same, and none holds a state.
    <Block key={at} block={block} />
  ));
}

function Block({ block }: { block: StepsCardBlock }) {
  if (block.kind === "note") {
    return <p className={block.numbers ? "muted num" : "muted prewrap"}>{block.text}</p>;
  }
  if (block.kind === "text") return <p className="prewrap">{block.text}</p>;
  if (block.kind === "lift") {
    const { name, max, estimated } = block.lift;
    return (
      <>
        {max ? (
          <LiftHead
            lift={name}
            max={correctTexts("Load", max.replace(".", ","))}
            estimatedFrom={estimated ? "" : undefined}
          />
        ) : (
          <div className="lift-head">
            <FigurePictogram movement={name} />
            <h4 className="lift-name">{name}</h4>
          </div>
        )}
        <ol className="sets-view">
          {block.sets.map((set, at) => (
            // biome-ignore lint/suspicious/noArrayIndexKey: two lines of sets may be the same.
            <li key={at}>{set}</li>
          ))}
        </ol>
      </>
    );
  }
  return (
    <>
      {block.title !== null && <h3 className="label">{block.title}</h3>}
      <ul className="movement-lines">
        {block.lines.map((line, at) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: a movement may be there twice.
          <MovementLine key={at} movement={line.figure}>
            {line.said}
          </MovementLine>
        ))}
      </ul>
    </>
  );
}
