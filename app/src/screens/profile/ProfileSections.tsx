import { useToday } from "../../clock";
import { Card } from "../../components/Card";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { SectionHead } from "../../components/SectionHead";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { athleteChooseSex, athleteDefaultFor } from "../../rules/athlete";
import { bodyWeightReceived } from "../../rules/body-weight";
import { compositionOf } from "../../rules/composition-chart";
import type { Day } from "../../rules/days";
import type { Sex } from "../../rules/sex";
import { weightsNewestFirst } from "../../rules/weights";
import { type Database, save } from "../../storage/database";
import { database } from "../../storage/storage";
import { athletes, bodyWeights } from "../../storage/tables";
import { SaveFailed } from "../skills/SaveFailed";
import { say } from "./notice";
import { kg, shortDay, texts } from "./texts";
import { useSave } from "./useSave";

async function readSections(data: Database, today: Day) {
  const weights = await data.all(bodyWeights);
  return {
    athlete: await theAthlete(data),
    lastWeight: weightsNewestFirst(weights)[0] ?? null,
    // The latest weigh-in that brought a body composition, however old.
    composition: compositionOf(weights, today)?.last ?? null,
  };
}

/** The settings, the sex and the measurements, each row with its current values: Index.cshtml. */
export function ProfileSections() {
  const read = useData(readSections, useToday());
  const { failed, run } = useSave();
  if (!read) return null;
  const { athlete, lastWeight, composition } = read;
  const chooseSex = (sex: Sex) =>
    run(async () => {
      const data = await database();
      await data.write(save(athletes, athleteChooseSex(await data.athlete(), sex)));
      say({ page: "/profile", text: texts("Sex.Saved"), stays: true });
    });
  const summary = () => {
    const { fatMassKg: fat, muscleMassKg: muscle } = composition ?? { fatMassKg: null, muscleMassKg: null };
    if (fat && muscle) return texts("Composition.Summary", kg(fat), kg(muscle));
    return fat ? texts("Composition.Summary.Fat", kg(fat)) : texts("Composition.Summary.Muscle", kg(muscle));
  };
  return (
    <>
      <section className="stack-sm" aria-labelledby="h-settings">
        <SectionHead id="h-settings" title={texts("Settings.Title")} />
        <List>
          <Row
            href="#/profile/run"
            title={texts("Run.Title")}
            note={texts(
              "Run.Summary",
              String(athlete.countdownSeconds),
              String(athlete.barKg),
              String(Math.floor(athlete.partRestSeconds / 60)),
            )}
          />
          <Row
            href="#/profile/standards"
            title={texts("Defaults.Title")}
            note={texts(
              "Defaults.Summary",
              kg(athleteDefaultFor(athlete, "box")),
              kg(athleteDefaultFor(athlete, "dumbbell")),
              kg(athleteDefaultFor(athlete, "kettlebell")),
            )}
          />
          <Row
            href="#/profile/target"
            title={texts("Target.Title")}
            note={
              athlete.weeklyTarget === null
                ? texts("Target.None")
                : texts("Target.Summary", String(athlete.weeklyTarget))
            }
          />
        </List>
      </section>
      <section className="stack-sm" aria-labelledby="h-sex">
        <SectionHead id="h-sex" title={texts("Sex.Title")} />
        <Card gap="sm">
          {failed && <SaveFailed />}
          <SegmentedChoice
            label={<span className="visually-hidden">{texts("Sex.Label")}</span>}
            hint={texts("Sex.Hint")}
            options={[
              { value: "men", text: texts("Sex.men") },
              { value: "women", text: texts("Sex.women") },
            ]}
            value={athlete.sex}
            onChange={chooseSex}
          />
        </Card>
      </section>
      <section className="stack-sm" aria-labelledby="h-body">
        <SectionHead id="h-body" title={texts("Body.Title")} />
        <List>
          <Row
            href="#/profile/height"
            title={texts("Height.Label")}
            note={athlete.heightCm === null ? texts("Body.None") : texts("Height.Cm", String(athlete.heightCm))}
          />
          <Row
            href={lastWeight ? "#/profile/weight" : "#/profile/weight/new"}
            title={texts("Weight.Label")}
            note={
              lastWeight
                ? texts(
                    bodyWeightReceived(lastWeight) ? "Weight.Summary.Withings" : "Weight.Summary",
                    kg(lastWeight.weightKg),
                    shortDay(lastWeight.measuredOn),
                  )
                : texts("Body.None")
            }
          />
          {composition && <Row href="#/profile/composition" title={texts("Composition.Title")} note={summary()} />}
        </List>
        <p className="muted small">{texts("Body.Private")}</p>
      </section>
    </>
  );
}
