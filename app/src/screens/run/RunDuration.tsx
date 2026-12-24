import { useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { BACK } from "../../navigation";
import { durationOpensOn } from "../../rules/duration";
import { DurationPicker } from "../correct/DurationPicker";
import { correctTexts } from "../correct/words";

/** The duration of the session, corrected before it is saved. The arrow goes back without a change. */
export function RunDuration({ minutes, onSave }: { minutes: number | null; onSave: (minutes: number) => void }) {
  const [chosen, setChosen] = useState(() => durationOpensOn(minutes));
  return (
    <section className="stack">
      <BackTitle href={BACK} title={correctTexts("Duration.Title")} />
      <DurationPicker minutes={chosen} onChange={setChosen} />
      <ActionBar>
        <Button look="primary" block icon="i-check" onClick={() => onSave(chosen)}>
          {correctTexts("Duration.Save")}
        </Button>
      </ActionBar>
    </section>
  );
}
