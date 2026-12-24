import { useToday } from "../../clock";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { WEIGHT_FORM_FIRST_KG, WEIGHT_FORM_START_KG, weightFormLast } from "../../rules/weights";
import type { Database } from "../../storage/database";
import { bodyWeights } from "../../storage/tables";
import { SettingsTitle } from "./SettingsForm";
import { texts } from "./texts";
import { WeightForm } from "./WeightForm";

/** Null before the first typed weight. */
async function readLast(data: Database) {
  return { last: weightFormLast(await data.all(bodyWeights, "source is null")) };
}

/** Today and the last weight typed are proposed. */
function NewWeight() {
  const today = useToday();
  const read = useData(readLast);
  if (!read) return <SettingsTitle title={texts("Weight.New")} form />;
  return (
    <WeightForm
      title={texts("Weight.New")}
      corrected={null}
      startKg={read.last ? Number(read.last.toString()) : WEIGHT_FORM_START_KG}
      startDay={today}
      tiles={read.last === null ? WEIGHT_FORM_FIRST_KG : undefined}
    />
  );
}

export default page("/profile/weight/new", NewWeight);
