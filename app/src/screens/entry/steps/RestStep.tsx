import { useState } from "react";
import { Button } from "../../../components/Button";
import { PART_MOVEMENT_MAX_REST_SECONDS, PART_MOVEMENT_MIN_REST_SECONDS } from "../../../rules/session-rules";
import { stepsMovementsAt, stepsWithLineAt, stepsWithPart } from "../../../rules/steps-flow";
import { newStepsRest, STEPS_USUAL_RESTS, stepsFollowRests } from "../../../rules/steps-rules";
import { StepPage } from "../StepPage";
import { texts } from "../source";
import { usePart, useStep } from "../step";
import { chosenMovement } from "./chosen";
import { Duration } from "./Duration";

/** A rest between two parts, which is this page alone, or one among the movements of a Renfo. */
export function RestStep() {
  const { at } = useStep();
  return at.line === undefined && at.movement === undefined ? <PartRest /> : <RestAmong />;
}

function PartRest() {
  const { entry, at, change, next } = useStep();
  const part = usePart();
  return (
    <RestPage
      hint={texts("Steps.Rest.Hint")}
      seconds={part.rest}
      onChange={(rest) => change((now) => stepsWithPart(now, at.part, (each) => ({ ...each, rest })))}
      onSubmit={() => next(stepsWithPart(entry, at.part, (each) => ({ ...each, given: true })))}
    />
  );
}

/** Taken after each set, or once in each round. */
function RestAmong() {
  const { entry, at, source, change, next } = useStep();
  const part = usePart();
  const [first] = useState(
    () =>
      (at.line === undefined ? undefined : stepsMovementsAt(part, at)[at.line]) ??
      newStepsRest(chosenMovement(source, at.movement ?? "").movement, "", "60"),
  );
  const line = entry.typed && !("sets" in entry.typed.line) ? entry.typed.line : first;
  const of = (rests: readonly string[] | null) => rests?.[0] || "60";
  const keep = () => {
    // Rests that differ keep their times until another is chosen.
    const kept = of(line.rests) === of(first.rests) ? first : line;
    next(
      stepsWithPart(entry, at.part, (each) => {
        const changed = stepsWithLineAt(each, at, kept);
        return at.line === undefined ? stepsFollowRests(changed) : changed;
      }),
    );
  };
  return (
    <RestPage
      hint={texts(part.type === "accessory" && !part.bySets ? "Steps.Free.Rest.Hint" : "Edit.Rest.Hint")}
      seconds={of(line.rests)}
      onChange={(seconds) => {
        const rests = first.rests?.map(() => seconds) ?? [seconds];
        change((now) => ({ ...now, typed: { at, line: { ...first, rests } } }));
      }}
      onSubmit={keep}
    />
  );
}

interface RestPageProps {
  hint: string;
  seconds: string;
  onChange: (seconds: string) => void;
  onSubmit: () => void;
}

function RestPage({ hint, seconds, onChange, onSubmit }: RestPageProps) {
  return (
    <StepPage
      title={texts("Steps.Rest.Title")}
      onSubmit={onSubmit}
      actions={
        <Button type="submit" look="primary">
          {texts("Steps.Continue")}
        </Button>
      }
    >
      <div className="stack-sm">
        <Duration
          label={texts("Steps.Duration")}
          value={Number(seconds)}
          onChange={(rest) => onChange(String(rest))}
          usual={STEPS_USUAL_RESTS}
          least={PART_MOVEMENT_MIN_REST_SECONDS}
          most={PART_MOVEMENT_MAX_REST_SECONDS}
        />
        <p className="hint">{hint}</p>
      </div>
    </StepPage>
  );
}
