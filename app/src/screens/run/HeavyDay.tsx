import { AdjustedValue } from "../../components/AdjustedValue";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { type Felt, heavyAnswers, type Rise } from "../../rules/heavy-day";
import type { Movements } from "../../rules/movement";
import { runNumber } from "../../rules/run-text";
import { texts } from "./words";

/** What made the day a heavy one: « Fatigue à 8 sur 10 ». */
function reasonOf(felt: Felt | null): string {
  const { fatigue, soreness } = heavyAnswers(felt);
  if (fatigue !== null && soreness !== null) return texts("Heavy.Both", String(fatigue), String(soreness));
  return fatigue !== null ? texts("Heavy.Fatigue", String(fatigue)) : texts("Heavy.Soreness", String(soreness));
}

/** What a movement goes back to, said once however many lines have it. */
function backTo(rises: readonly Rise[], movements: Movements) {
  const lines = rises.map(({ movementId, reps, load }) => ({
    name: movements.get(movementId)?.name ?? "",
    changes: [
      ...(load ? [{ from: runNumber(load.from), to: `${runNumber(load.to)} kg` }] : []),
      ...(reps
        ? [{ from: String(reps.from), to: texts(reps.to === 1 ? "Heavy.Reps.One" : "Heavy.Reps", String(reps.to)) }]
        : []),
    ],
  }));
  return [...new Map(lines.map((line) => [JSON.stringify(line), line]))];
}

/** « Pas de hausse aujourd’hui »: the run of a heavy day does the last time again, unless the athlete keeps the plan. */
export function HeavyDay({
  feeling,
  rises,
  isKept,
  movements,
  onKeep,
}: {
  feeling: Felt | null;
  rises: readonly Rise[];
  /** The plan is kept as it is. */
  isKept: boolean;
  movements: Movements;
  onKeep: (keeps: boolean) => void;
}) {
  const reason = reasonOf(feeling);
  return (
    <Alert
      role="status"
      title={texts(isKept ? "Heavy.Kept.Title" : "Heavy.Title")}
      {...(isKept && { icon: "i-check" as const })}
    >
      <div className="stack-sm">
        <p>{texts(isKept ? "Heavy.Kept.Note" : "Heavy.Note", reason)}</p>
        {!isKept && (
          <ul>
            {backTo(rises, movements).map(([key, { name, changes }]) => (
              <li key={key}>
                {texts("Heavy.Movement", name)}{" "}
                {changes.map((change, i) => (
                  <span key={change.to}>
                    {i > 0 && ", "}
                    <AdjustedValue {...change} />
                  </span>
                ))}
              </li>
            ))}
          </ul>
        )}
        <Button small onClick={() => onKeep(!isKept)}>
          {texts(isKept ? "Heavy.Hold" : "Heavy.Keep")}
        </Button>
      </div>
    </Alert>
  );
}
