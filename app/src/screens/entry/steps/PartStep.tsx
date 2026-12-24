import { useEffect, useRef, useState } from "react";
import { Alert } from "../../../components/Alert";
import { planStepsIsDrawn } from "../../../rules/plan-steps";
import { type StepsPlace, stepsWithPart } from "../../../rules/steps-flow";
import { stepsProblemOf } from "../../../rules/steps-rules";
import { stepsProblemSaid } from "../../../rules/steps-text";
import { CorrectPart, lineKey, type PartDraws } from "../../correct/CorrectPart";
import { atRandom, proposalTexts, useMove } from "../proposal";
import { words } from "../source";
import { usePart, useStep } from "../step";

/** The page of a part of a proposed session: the one of a correction, whose movements can be drawn or chosen. */
export function PartStep() {
  const step = useStep();
  const { entry, at, change, fail, go, next } = step;
  const part = usePart();
  const move = useMove(entry.proposal);
  const [rolled, setRolled] = useState<PartDraws["rolled"]>(null);
  const [said, setSaid] = useState<"Plan.Draw.Nothing" | "Plan.Draw.Failed" | null>(null);
  const saying = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (said) saying.current?.scrollIntoView({ block: "nearest" });
  }, [said]);

  /** A part with something wrong says it before a movement is changed: the load is worked out from the whole of it. */
  const isRight = () => {
    const problem = stepsProblemOf(part);
    fail(
      problem && {
        field: problem.code === "blockRoundsInvalid" ? "rounds" : "list",
        message: stepsProblemSaid(problem, words),
      },
    );
    return !problem;
  };
  const roll = (line: StepsPlace) => {
    setSaid(null);
    if (!move || !isRight()) return;
    const moved = move(entry.parts, line, atRandom);
    if (moved === null || moved === "nothing") {
      return setSaid(moved === null ? "Plan.Draw.Failed" : "Plan.Draw.Nothing");
    }
    change((now) => stepsWithPart(now, at.part, () => moved));
    setRolled((last) => ({ at: lineKey(line), times: (last?.times ?? 0) + 1 }));
  };
  return (
    <CorrectPart
      correction={{
        entry,
        place: at,
        error: step.error,
        change: (changed) => {
          setSaid(null);
          change(changed);
        },
        fail,
        // Each page that is opened from here comes back here.
        go: (to, from) => go({ ...(to as StepsPlace), back: true }, from),
        home: next,
      }}
      draws={
        planStepsIsDrawn(part)
          ? { onRoll: roll, onChoose: (line) => isRight() && go({ ...line, back: true }), rolled }
          : undefined
      }
      said={
        said && (
          <div ref={saying}>
            <Alert role="status" kind={said === "Plan.Draw.Failed" ? "warn" : "info"}>
              {proposalTexts(said)}
            </Alert>
          </div>
        )
      }
    />
  );
}
