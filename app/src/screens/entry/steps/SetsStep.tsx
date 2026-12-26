import { useState } from "react";
import { Button } from "../../../components/Button";
import { Check } from "../../../components/Check";
import { FigurePictogram } from "../../../components/FigurePictogram";
import { SegmentedChoice } from "../../../components/SegmentedChoice";
import { type EditedSet, type SetColumn, SetList } from "../../../components/SetList";
import { PART_MOVEMENT_MAX_SETS } from "../../../rules/session";
import { partFormNumber } from "../../../rules/session-form";
import type { StepsLine, StepsRow } from "../../../rules/session-steps";
import { standardsValues } from "../../../rules/standards";
import { stepsMovementsAt, stepsWithLineAt, stepsWithPart } from "../../../rules/steps-flow";
import {
  newStepsSets,
  stepsChangeWay,
  stepsCheckRows,
  stepsFollowRests,
  stepsHasBlankRow,
} from "../../../rules/steps-rules";
import { StepPage } from "../StepPage";
import { texts } from "../source";
import { errorOf, usePart, useStep } from "../step";
import { chosenMovement } from "./chosen";

interface RowSet extends EditedSet {
  readonly row: StepsRow;
}

/** The sets of a movement of a Renfo, one row each, which may differ. */
export function SetsStep() {
  const step = useStep();
  const { entry, at, source, change, fail, next } = step;
  const part = usePart();
  const [first] = useState((): StepsLine => {
    const kept = at.line === undefined ? undefined : stepsMovementsAt(part, at)[at.line];
    if (kept) return kept;
    const { movement, start } = chosenMovement(source, at.movement ?? "");
    return newStepsSets(part, movement, "", start);
  });
  // A set saved with nothing on it may stay so.
  const [open] = useState(() => stepsHasBlankRow(first));
  const line = entry.typed && !("sets" in entry.typed.line) ? entry.typed.line : first;
  const { load } = line;
  const [cols, rows] = [line.cols ?? [], line.rows ?? []];
  const set = (changed: StepsLine) => {
    // The place of what was wrong may be another set now.
    if (step.error) fail(null);
    change((now) => ({ ...now, typed: { at, line: changed } }));
  };

  const columns = cols.map((unit): SetColumn => {
    const standard = load === "box" ? unit === "cm" : (load === "dumbbell" || load === "kettlebell") && unit === "kg";
    return {
      unit: unit as SetColumn["unit"],
      ...(standard && { choices: standardsValues(load as "box" | "dumbbell" | "kettlebell").map(partFormNumber) }),
    };
  });
  const relist = (sets: readonly (RowSet | EditedSet)[]) =>
    set({
      ...line,
      rows: sets.map((each): StepsRow => {
        const typed = each.values.map((value) => value.trim().replace(".", ","));
        if ("row" in each) return { ...each.row, v: typed, warm: each.warmup === true };
        // The reps of a set in max are its own: a set just added has none yet.
        const v = line.max ? typed.map((value, c) => (cols[c] === "reps" ? "" : value)) : typed;
        return { v, pair: rows.at(-1)?.pair === true, was: [], warm: false };
      }),
    });

  const keep = () => {
    const wrong = stepsCheckRows(line, open);
    if (wrong) {
      const unit = cols[wrong.col];
      return fail({
        field: "list",
        message: texts(
          unit === "reps"
            ? "Steps.Figures.RepsInvalid"
            : unit === "kg" && rows[wrong.row]?.v[wrong.col] !== ""
              ? "Steps.Figures.LoadInvalid"
              : "Edit.Sets.Invalid",
        ),
      });
    }
    const kept = { ...line, count: cols[0] ?? line.count };
    next(stepsWithPart(entry, at.part, (each) => stepsFollowRests(stepsWithLineAt(each, at, kept))));
  };

  const message = errorOf(step, "list");
  const place = message === undefined ? null : (stepsCheckRows(line, open) ?? { row: 0, col: 0 });
  const [way] = cols;
  return (
    <StepPage
      title={line.name}
      picture={
        <span className="lift-picks step-figure">
          <FigurePictogram movement={line.name} />
        </span>
      }
      onSubmit={keep}
      actions={
        <Button type="submit" look="primary">
          {texts("Edit.Ok")}
        </Button>
      }
    >
      {part.type === "accessory" && line.takesReps && (way === "reps" || way === "s") && (
        <SegmentedChoice
          label={texts("Steps.Figures.Goal")}
          options={[
            { value: "reps", text: texts("Sets.Reps") },
            { value: "max", text: texts("MaxReps") },
            { value: "s", text: texts("Field.Time") },
          ]}
          value={line.max ? "max" : way}
          onChange={(chosen) => set(stepsChangeWay(line, chosen))}
        />
      )}
      {line.max && rows.every(({ v }) => v[0] === "") && <p className="hint">{texts("Steps.Renfo.Max.Hint")}</p>}
      <SetList<RowSet>
        // The values that may be chosen are those of its columns.
        key={line.max ? "max" : way}
        columns={columns}
        sets={rows.map((row) => ({ values: row.v, warmup: row.warm, row }))}
        onChange={relist}
        warmup={line.warmSets}
        most={PART_MOVEMENT_MAX_SETS}
        {...(message !== undefined && place && { error: { set: place.row, column: place.col, text: message } })}
      />
      {cols.includes("kg") && (load === "dumbbell" || load === "kettlebell" || rows.some(({ pair }) => pair)) && (
        <Check
          checked={rows.every(({ pair }) => pair)}
          onChange={(pair) => set({ ...line, rows: rows.map((row) => ({ ...row, pair })) })}
        >
          {texts("Steps.Figures.Pair")}
        </Check>
      )}
    </StepPage>
  );
}
