import { useState } from "react";
import { Button } from "../../components/Button";
import { theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { ATHLETE_MAX_HEIGHT_CM, ATHLETE_MIN_HEIGHT_CM, type Athlete, athleteChooseHeight } from "../../rules/athlete";
import { save } from "../../storage/database";
import { database } from "../../storage/storage";
import { athletes } from "../../storage/tables";
import { MeasureWheel } from "./MeasureWheel";
import { SettingsForm, SettingsTitle } from "./SettingsForm";
import { texts } from "./texts";
import { backToProfile, useSave } from "./useSave";

/** Where the wheel starts without a height. */
const START_CM = 170;

function Form({ athlete }: { athlete: Athlete }) {
  const [cm, setCm] = useState(athlete.heightCm ?? START_CM);
  const { busy, failed, run } = useSave();
  const keep = (height: number | null, said: string) =>
    run(async () => {
      const data = await database();
      const chosen = athleteChooseHeight(await data.athlete(), height);
      if (!chosen) return;
      await data.write(save(athletes, chosen));
      backToProfile(said);
    });
  return (
    <SettingsForm
      title={texts("Height.Label")}
      busy={busy}
      failed={failed}
      onSave={() => keep(cm, texts("Height.Saved"))}
    >
      <MeasureWheel
        measure="Height"
        value={cm}
        onChange={setCm}
        least={ATHLETE_MIN_HEIGHT_CM}
        most={ATHLETE_MAX_HEIGHT_CM}
      />
      {athlete.heightCm !== null && (
        <Button block look="danger" icon="i-trash" busy={busy} onClick={() => keep(null, texts("Height.Removed"))}>
          {texts("Height.Remove")}
        </Button>
      )}
    </SettingsForm>
  );
}

function Height() {
  const athlete = useData(theAthlete);
  return athlete ? <Form athlete={athlete} /> : <SettingsTitle title={texts("Height.Label")} />;
}

export default page("/profile/height", Height);
