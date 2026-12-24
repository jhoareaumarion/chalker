import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { type Definition, DefinitionList } from "../../components/DefinitionList";
import { LinkButton } from "../../components/LinkButton";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { type BodyWeight, bodyWeightReceived } from "../../rules/body-weight";
import { weightDelete } from "../../rules/weights";
import { type Database, remove, save } from "../../storage/database";
import { database } from "../../storage/storage";
import { bodyWeights } from "../../storage/tables";
import { componentTexts } from "../../texts/texts";
import { SaveFailed } from "../skills/SaveFailed";
import { NotFound } from "./NotFound";
import { SettingsTitle } from "./SettingsForm";
import { clockTime, kg, longDay, texts } from "./texts";
import { backToProfile, useSave } from "./useSave";
import { backToWeights } from "./WeightForm";

async function readWeight(data: Database, id: string) {
  return { weight: await data.find(bodyWeights, id) };
}

function valuesOf(weight: BodyWeight): Definition[] {
  const measure = (term: string, value: BodyWeight["weightKg"]) =>
    value ? [{ term, value: texts("Weight.Kg", kg(value)), num: true }] : [];
  const day = longDay(weight.measuredOn);
  return [
    ...measure(texts("Weight.Label"), weight.weightKg),
    ...measure(texts("Composition.Fat"), weight.fatMassKg),
    ...measure(texts("Composition.Muscle"), weight.muscleMassKg),
    ...(bodyWeightReceived(weight)
      ? [
          { term: texts("Weight.Date"), value: texts("WeighIn.At", day, clockTime(weight.measuredAt)) },
          { term: texts("WeighIn.Source"), value: texts("Withings.Name") },
        ]
      : [{ term: texts("Weight.Date"), value: day }]),
  ];
}

/**
 * Deletes a weight after confirmation. A received weigh-in keeps its row without its values, so that the next read does
 * not bring it back (ADR 0058).
 */
function Question({ weight }: { weight: BodyWeight }) {
  const { busy, failed, run } = useSave();
  const received = bodyWeightReceived(weight);
  const submit = () =>
    run(async () => {
      const data = await database();
      const forgotten = weightDelete(weight, new Date());
      await data.write(forgotten ? save(bodyWeights, forgotten) : remove(bodyWeights, weight.id));
      const left = await data.all(bodyWeights, "weight_kg is not null");
      if (left.length > 0) backToWeights(texts("Weight.Deleted"));
      else backToProfile(texts("Weight.Deleted"));
    });
  return (
    <form
      className="stack-lg"
      onSubmit={(event) => {
        event.preventDefault();
        submit();
      }}
    >
      <SettingsTitle title={texts(received ? "WeighIn.Delete.Title" : "Weight.Delete.Title")} form />
      {failed && <SaveFailed />}
      <div className="reflow">
        <Card>
          <DefinitionList items={valuesOf(weight)} />
        </Card>
      </div>
      <Alert kind="warn">{texts(received ? "WeighIn.Delete.Warning" : "Weight.Delete.Warning")}</Alert>
      <ActionBar>
        <LinkButton href={BACK} look="ghost">
          {componentTexts("Cancel")}
        </LinkButton>
        <Button type="submit" look="danger-solid" icon="i-trash" busy={busy}>
          {texts("Weight.Delete.Submit")}
        </Button>
      </ActionBar>
    </form>
  );
}

function DeleteWeight({ id }: { id: string }) {
  const read = useData(readWeight, id);
  if (!read) return null;
  return read.weight?.weightKg ? <Question weight={read.weight} /> : <NotFound />;
}

export default page("/profile/weight/:id/delete", DeleteWeight);
