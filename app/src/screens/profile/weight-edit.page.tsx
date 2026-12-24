import { LinkButton } from "../../components/LinkButton";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { bodyWeightReceived } from "../../rules/body-weight";
import type { Database } from "../../storage/database";
import { bodyWeights } from "../../storage/tables";
import { NotFound } from "./NotFound";
import { SettingsTitle } from "./SettingsForm";
import { texts } from "./texts";
import { WeightForm } from "./WeightForm";

/** A typed weight: a received one is corrected at Withings (ADR 0058). */
async function readTyped(data: Database, id: string) {
  const weight = await data.find(bodyWeights, id);
  return { weight: weight && !bodyWeightReceived(weight) ? weight : null };
}

function EditWeight({ id }: { id: string }) {
  const read = useData(readTyped, id);
  if (!read) return <SettingsTitle title={texts("Weight.Edit")} form />;
  const { weight } = read;
  if (!weight?.weightKg) return <NotFound />;
  return (
    <WeightForm
      title={texts("Weight.Edit")}
      corrected={weight}
      startKg={Number(weight.weightKg.toString())}
      startDay={weight.measuredOn}
    >
      <LinkButton href={`#/profile/weight/${id}/delete`} block look="danger" icon="i-trash">
        {texts("Weight.Delete")}
      </LinkButton>
    </WeightForm>
  );
}

export default page("/profile/weight/:id/edit", EditWeight);
