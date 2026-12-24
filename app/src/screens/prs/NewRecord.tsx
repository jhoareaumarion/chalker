import { useState } from "react";
import { useToday } from "../../clock";
import { SelectField } from "../../components/SelectField";
import { addRecord } from "../../data/records";
import { useData } from "../../data/useData";
import { database } from "../../storage/storage";
import { RecordForm } from "./RecordForm";
import { openLift } from "./recordPages";
import { readLiftChoices } from "./recordReaders";
import { recordTexts as texts } from "./recordTexts";

/** « Enregistrer un max » (Prs/New.cshtml), of the lift the page was opened from, else of the first of the list. */
export function NewRecord({ lift }: { lift: string | null }) {
  const lifts = useData(readLiftChoices);
  return lifts ? <Form lift={lift} lifts={lifts} /> : null;
}

function Form({ lift, lifts }: { lift: string | null; lifts: readonly { id: string; name: string }[] }) {
  const today = useToday();
  const [chosen, setChosen] = useState(() => (lifts.find((l) => l.id === lift) ?? lifts[0])?.id ?? "");
  // Today when the page opened: it does not move under what is typed.
  const [day] = useState(today);
  return (
    <RecordForm
      title={texts("Record.Title")}
      today={today}
      initial={{ reps: 1, load: "", date: day, note: "" }}
      lift={(error) => (
        <SelectField
          label={texts("Record.Lift")}
          hint={texts("Record.Lift.Hint")}
          error={error}
          value={chosen}
          onChange={setChosen}
          options={lifts.map(({ id, name }) => ({ value: id, text: name }))}
        />
      )}
      submit={texts("Record.Submit")}
      onSubmit={async (values) => {
        const written = await addRecord(await database(), chosen, values, today);
        if (written.errors) return written.errors;
        openLift(written.movementId, `/lifts/${written.movementId}/saved/${written.id}`);
        return null;
      }}
    />
  );
}
