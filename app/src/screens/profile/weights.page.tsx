import { useEffect, useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { LinkButton } from "../../components/LinkButton";
import { List } from "../../components/List";
import { RecordRow } from "../../components/RecordRow";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { Tag } from "../../components/Tag";
import { TextLink } from "../../components/TextLink";
import { theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { openInPlace } from "../../navigation";
import { page } from "../../page";
import { athleteShowWeightWithPrs } from "../../rules/athlete";
import { type BodyWeight, bodyWeightReceived } from "../../rules/body-weight";
import { weightsNewestFirst } from "../../rules/weights";
import { type Database, save } from "../../storage/database";
import { database } from "../../storage/storage";
import { athletes, bodyWeights } from "../../storage/tables";
import { SaveFailed } from "../skills/SaveFailed";
import { useNotice } from "./notice";
import { SettingsTitle } from "./SettingsForm";
import { clockTime, kg, shortDay, texts } from "./texts";
import { useSave } from "./useSave";

const PAGE_SIZE = 30;

/** My weights, newest first, typed and received; not the weigh-ins that were deleted. */
async function readWeights(data: Database) {
  return {
    weights: weightsNewestFirst(await data.all(bodyWeights)),
    withPrs: (await theAthlete(data)).showsWeightWithPrs,
  };
}

/** The weight beside the records (ADR 0059): saved as soon as it is chosen. */
function WithPrs({ shown }: { shown: boolean }) {
  const { failed, run } = useSave();
  const choose = (choice: string) =>
    run(async () => {
      const data = await database();
      await data.write(save(athletes, athleteShowWeightWithPrs(await data.athlete(), choice === "show")));
    });
  return (
    <Card gap="sm">
      {failed && <SaveFailed />}
      <SegmentedChoice
        label={texts("WeightWithPrs.Label")}
        hint={texts("WeightWithPrs.Hint")}
        options={[
          { value: "show", text: texts("WeightWithPrs.Show") },
          { value: "hide", text: texts("WeightWithPrs.Hide") },
        ]}
        value={shown ? "show" : "hide"}
        onChange={choose}
      />
    </Card>
  );
}

function WeightRow({ weight }: { weight: BodyWeight }) {
  const value = weight.weightKg;
  if (!value) return null;
  const day = shortDay(weight.measuredOn);
  const load = texts("Weight.Kg", kg(value));
  // A received weigh-in is corrected at Withings: here it can only be deleted.
  if (bodyWeightReceived(weight)) {
    const time = clockTime(weight.measuredAt);
    return (
      <RecordRow
        load={load}
        date={day}
        note={
          <>
            <Tag>{texts("Withings.Name")}</Tag> <span className="muted small num">{time}</span>
          </>
        }
        action={
          <TextLink
            href={`#/profile/weight/${weight.id}/delete`}
            icon="i-trash"
            name={texts("WeighIn.Delete.Name", day, time, kg(value))}
          >
            {texts("Weight.Delete.Submit")}
          </TextLink>
        }
      />
    );
  }
  return (
    <RecordRow
      load={load}
      date={day}
      action={
        <TextLink
          href={`#/profile/weight/${weight.id}/edit`}
          icon="i-edit"
          name={texts("Weight.Correct.Name", day, kg(value))}
        >
          {texts("Weight.Correct")}
        </TextLink>
      }
    />
  );
}

function Weights() {
  const read = useData(readWeights);
  const notice = useNotice("/profile/weight");
  const [shown, setShown] = useState(PAGE_SIZE);
  const last = read?.weights[0];
  const empty = read !== undefined && !last;
  // Without a weight there is nothing to list: the form of the first one takes its place.
  useEffect(() => {
    if (empty) openInPlace((address) => address === "/profile/weight", "/profile/weight/new");
  }, [empty]);
  return (
    <div className="stack">
      <SettingsTitle title={texts("Weight.Label")} />
      {notice && (
        <Alert kind="success" role="status">
          {notice.text}
        </Alert>
      )}
      {read && last?.weightKg && (
        <>
          <p>
            <span className="muted">{texts("Weight.Last")}</span>{" "}
            <strong className="num">{texts("Weight.KgOn", kg(last.weightKg), shortDay(last.measuredOn))}</strong>
          </p>
          <WithPrs shown={read.withPrs} />
          {read.weights.some(bodyWeightReceived) && <p className="muted small">{texts("WeighIn.Hint")}</p>}
          <List>
            {read.weights.slice(0, shown).map((weight) => (
              <WeightRow key={weight.id} weight={weight} />
            ))}
          </List>
          {read.weights.length > shown && (
            <Button block onClick={() => setShown(shown + PAGE_SIZE)}>
              {texts("Weight.More")}
            </Button>
          )}
          <ActionBar>
            <LinkButton href="#/profile/weight/new" look="primary" icon="i-plus">
              {texts("Weight.New")}
            </LinkButton>
          </ActionBar>
        </>
      )}
    </div>
  );
}

export default page("/profile/weight", Weights);
