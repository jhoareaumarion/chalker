import { useEffect, useRef } from "react";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { classes } from "../../components/classes";
import { ErrorMessage } from "../../components/ErrorMessage";
import { LiftPictogram } from "../../components/LiftPictogram";
import { NumberInput } from "../../components/NumberInput";
import { maxError, START_LIFTS } from "../../data/start";
import { BACK } from "../../navigation";
import type { Day } from "../../rules/days";
import { recordTexts } from "../prs/recordTexts";
import { startTexts as texts } from "./words";

/** The six 1RMs, each optional. `refused`: how many times a load that cannot be saved was sent. */
export function Maxes({
  loads,
  today,
  refused,
  onChange,
  onDone,
}: {
  loads: Readonly<Record<string, string>>;
  today: Day;
  refused: number;
  onChange: (loads: Readonly<Record<string, string>>) => void;
  onDone: () => void;
}) {
  const list = useRef<HTMLUListElement>(null);
  useEffect(() => {
    if (refused > 0) list.current?.querySelector<HTMLInputElement>('[aria-invalid="true"]')?.focus();
  }, [refused]);
  return (
    <form
      className="stack"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        onDone();
      }}
    >
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Level.Maxes")} />
        <p>{texts("Maxes.Text")}</p>
      </div>
      <ul ref={list} className="picks">
        {START_LIFTS.map((lift) => {
          const id = `max-${lift.replaceAll(" ", "-").toLowerCase()}`;
          const load = loads[lift] ?? "";
          const error = refused > 0 ? maxError(load, today) : null;
          return (
            <li key={lift}>
              <div className={classes("card level-tile", error && "is-invalid")}>
                <LiftPictogram lift={lift} />
                <label className="level-tile-name" htmlFor={id}>
                  {lift}
                </label>
                <div className="with-unit">
                  <NumberInput
                    id={id}
                    value={load}
                    onChange={(value) => onChange({ ...loads, [lift]: value })}
                    decimal
                    width={6}
                    maxLength={6}
                    {...(error && { "aria-invalid": true, "aria-describedby": `${id}-error` })}
                  />
                  <span className="unit">{texts("Maxes.Unit")}</span>
                </div>
                {error && <ErrorMessage id={`${id}-error`}>{recordTexts(`Error.${error}`)}</ErrorMessage>}
              </div>
            </li>
          );
        })}
      </ul>
      <ActionBar>
        <Button type="submit" look="primary" icon="i-check">
          {texts("Done")}
        </Button>
      </ActionBar>
    </form>
  );
}
