import { useState } from "react";
import { ErrorMessage } from "../../components/ErrorMessage";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { type Athlete, athleteChooseDefaults, athleteDefaultFor } from "../../rules/athlete";
import { Decimal } from "../../rules/decimal";
import { type StandardKind, standardsValues } from "../../rules/standards";
import { save } from "../../storage/database";
import { database } from "../../storage/storage";
import { athletes } from "../../storage/tables";
import { SettingsForm, SettingsTitle } from "./SettingsForm";
import { kg, texts } from "./texts";
import { backToProfile, useSave } from "./useSave";

const LISTS = [
  { kind: "box", label: texts("Defaults.Box", "cm") },
  { kind: "dumbbell", label: texts("Defaults.Dumbbell", "kg") },
  { kind: "kettlebell", label: texts("Defaults.Kettlebell", "kg") },
] as const;

function Form({ athlete }: { athlete: Athlete }) {
  const [chosen, setChosen] = useState<Record<StandardKind, string>>(() => ({
    box: athleteDefaultFor(athlete, "box").toString(),
    dumbbell: athleteDefaultFor(athlete, "dumbbell").toString(),
    kettlebell: athleteDefaultFor(athlete, "kettlebell").toString(),
  }));
  const [refused, setRefused] = useState(false);
  const { busy, failed, run } = useSave();
  const submit = () =>
    run(async () => {
      const data = await database();
      const changed = athleteChooseDefaults(
        await data.athlete(),
        Decimal.of(chosen.box),
        Decimal.of(chosen.dumbbell),
        Decimal.of(chosen.kettlebell),
      );
      setRefused(!changed);
      if (!changed) return;
      await data.write(save(athletes, changed));
      backToProfile(texts("Defaults.Saved"));
    });
  return (
    <SettingsForm title={texts("Defaults.Title")} busy={busy} failed={failed} onSave={submit}>
      {refused && (
        <div role="alert">
          <ErrorMessage id="defaults-refused">{texts("Defaults.Refused")}</ErrorMessage>
        </div>
      )}
      <p className="hint">{texts("Defaults.Hint")}</p>
      {LISTS.map(({ kind, label }) => (
        <SegmentedChoice
          key={kind}
          label={label}
          look="values"
          options={standardsValues(kind).map((value) => ({ value: value.toString(), text: kg(value) }))}
          value={chosen[kind]}
          onChange={(value) => setChosen({ ...chosen, [kind]: value })}
        />
      ))}
    </SettingsForm>
  );
}

function Standards() {
  const athlete = useData(theAthlete);
  return athlete ? <Form athlete={athlete} /> : <SettingsTitle title={texts("Defaults.Title")} />;
}

export default page("/profile/standards", Standards);
