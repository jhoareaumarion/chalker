import { useState } from "react";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { type Athlete, athleteChooseWeeklyTarget } from "../../rules/athlete";
import { REGULARITY_MAX_TARGET, REGULARITY_MIN_TARGET } from "../../rules/regularity";
import { save } from "../../storage/database";
import { database } from "../../storage/storage";
import { athletes } from "../../storage/tables";
import { SettingsForm, SettingsTitle } from "./SettingsForm";
import { texts } from "./texts";
import { backToProfile, useSave } from "./useSave";

const LIMITS = { min: REGULARITY_MIN_TARGET, max: REGULARITY_MAX_TARGET };

const OPTIONS = [
  { value: "none", text: texts("Target.None") },
  ...Array.from({ length: LIMITS.max - LIMITS.min + 1 }, (_, i) => {
    const target = String(LIMITS.min + i);
    return { value: target, text: target };
  }),
];

function Form({ athlete }: { athlete: Athlete }) {
  const [choice, setChoice] = useState(String(athlete.weeklyTarget ?? "none"));
  const { busy, failed, run } = useSave();
  const submit = () =>
    run(async () => {
      const data = await database();
      const target = choice === "none" ? null : Number(choice);
      const chosen = athleteChooseWeeklyTarget(await data.athlete(), target, LIMITS);
      if (!chosen) return;
      await data.write(save(athletes, chosen));
      backToProfile(texts("Target.Saved"));
    });
  return (
    <SettingsForm title={texts("Target.Title")} busy={busy} failed={failed} onSave={submit}>
      <SegmentedChoice
        label={texts("Target.Label")}
        hint={texts("Target.Hint")}
        options={OPTIONS}
        value={choice}
        onChange={setChoice}
      />
    </SettingsForm>
  );
}

function Target() {
  const athlete = useData(theAthlete);
  return athlete ? <Form athlete={athlete} /> : <SettingsTitle title={texts("Target.Title")} />;
}

export default page("/profile/target", Target);
