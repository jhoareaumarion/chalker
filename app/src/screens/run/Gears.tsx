import { useState } from "react";
import { catalogues } from "../../catalogues";
import { type Equipment as Drawn, EquipmentPictogram } from "../../components/EquipmentPictogram";
import { ErrorMessage } from "../../components/ErrorMessage";
import { GearBar } from "../../components/GearBar";
import { GearList } from "../../components/GearList";
import { PlatePictogram } from "../../components/PlatePictogram";
import { Segments } from "../../components/Segments";
import { Decimal } from "../../rules/decimal";
import { RUN_BARS, runPlates } from "../../rules/run-model";
import { runBarKg } from "../../rules/run-progress";
import { type RunBarGear, runGears } from "../../rules/run-text";
import type { Equipment } from "../../rules/session-equipment";
import type { RunStep } from "../../rules/session-run";
import type { OpenRun, RunState } from "../../run/openRun";
import { runWords } from "../../run/words";
import { texts } from "./words";

export interface GearsProps {
  run: OpenRun;
  state: RunState;
  equipment: readonly Equipment[];
  steps: readonly RunStep[];
  /** Chooses another bar: before the run only. */
  onBar?: (kg: number) => void;
}

/** What these steps need: the bar and its plates, then the rest. */
export function Gears({ run, state: { blocks, plan, progress }, equipment, steps, onBar }: GearsProps) {
  const { movements } = run.source;
  const kg = runBarKg(plan, progress);
  const takenOut = runPlates(blocks, kg, movements, catalogues.movements);
  const { bar, others } = runGears(runWords, equipment, steps, Decimal.of(kg), takenOut, movements);
  return (
    <>
      {bar && (onBar ? <ChosenBar bar={bar} kg={kg} onBar={onBar} /> : <Bar name={bar.name} />)}
      {bar && (bar.plates.length > 0 || bar.alone || bar.unmade.length > 0) && (
        <div className="stack-sm" aria-live={onBar && "polite"}>
          <p className="eyebrow">{texts("Run.Plates.For", String(kg))}</p>
          {bar.plates.length > 0 && (
            <GearList
              gears={bar.plates.map(({ plateKg, name, note }) => ({
                name,
                note,
                picture: <PlatePictogram kg={Number(plateKg.toString())} />,
              }))}
            />
          )}
          {bar.alone && <p className="muted">{bar.alone}</p>}
          {bar.unmade.map((line, i) => (
            <ErrorMessage key={line} id={`no-plates-${i}`}>
              {line}
            </ErrorMessage>
          ))}
        </div>
      )}
      {others.length > 0 && (
        <>
          {bar && <p className="eyebrow">{texts("Run.Equipment.Other")}</p>}
          <GearList
            gears={others.map(({ implement, name, note }) => ({
              name,
              ...(note !== null && { note }),
              picture: <EquipmentPictogram equipment={implement as Drawn} />,
            }))}
          />
        </>
      )}
    </>
  );
}

const Bar = ({ name }: { name: string }) => (
  <div className="gear gear-bar">
    <EquipmentPictogram equipment="barbell" />
    <span className="gear-name num">{name}</span>
  </div>
);

function ChosenBar({ bar, kg, onBar }: { bar: RunBarGear; kg: number; onBar: (kg: number) => void }) {
  const [open, setOpen] = useState(false);
  return (
    <GearBar
      name={bar.name}
      change={texts("Run.Bar.Change")}
      question={texts("Run.Bar.Which")}
      open={open}
      onOpen={setOpen}
    >
      <Segments
        options={RUN_BARS.map((each) => ({ value: String(each), text: texts("Run.Bar.Kg", String(each)) }))}
        value={String(kg)}
        onChange={(chosen) => onBar(Number(chosen))}
      />
    </GearBar>
  );
}
