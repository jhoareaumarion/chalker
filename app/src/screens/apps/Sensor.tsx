import { useState } from "react";
import { Alert } from "../../components/Alert";
import { RadioList } from "../../components/RadioList";
import { theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { type Athlete, type AthleteSensor, athleteChoosePolarSensor } from "../../rules/athlete";
import { save } from "../../storage/database";
import { database } from "../../storage/storage";
import { athletes } from "../../storage/tables";
import { SaveBar } from "../profile/SettingsForm";
import { useSave } from "../profile/useSave";
import { SaveFailed } from "../skills/SaveFailed";
import { texts } from "./words";

const CHOICES = ["auto", "chest", "wrist"] as const;

function Form({ athlete }: { athlete: Athlete }) {
  const [sensor, setSensor] = useState<AthleteSensor | "auto">(athlete.polarSensor ?? "auto");
  const [saved, setSaved] = useState(false);
  const { busy, failed, run } = useSave();
  const keep = () =>
    run(async () => {
      const data = await database();
      const chosen = athleteChoosePolarSensor(await data.athlete(), sensor === "auto" ? null : sensor);
      if (!chosen) return;
      await data.write(save(athletes, chosen));
      setSaved(true);
    });
  return (
    <form
      className="stack"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        keep();
      }}
    >
      {failed && <SaveFailed />}
      {saved && (
        <Alert kind="success" role="status">
          {texts("Sensor.Saved")}
        </Alert>
      )}
      <RadioList
        label={texts("Sensor")}
        hint={texts("Sensor.Hint")}
        options={CHOICES.map((value) => ({
          value,
          text: texts(`Sensor.${value}`),
          note: texts(`Sensor.${value}.Hint`),
        }))}
        value={sensor}
        onChange={(value) => {
          setSaved(false);
          setSensor(value);
        }}
      />
      <SaveBar busy={busy} />
    </form>
  );
}

/** What measures the heart rate of the sessions, for a watch (profil-montre.html). */
export function Sensor() {
  const athlete = useData(theAthlete);
  return athlete && <Form athlete={athlete} />;
}
