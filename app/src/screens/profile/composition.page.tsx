import { useEffect } from "react";
import { useToday } from "../../clock";
import { DefinitionList } from "../../components/DefinitionList";
import { useData } from "../../data/useData";
import { openInPlace } from "../../navigation";
import { page } from "../../page";
import { bodyWeightFatPercent } from "../../rules/body-weight";
import { type Composition, compositionOf } from "../../rules/composition-chart";
import type { Day } from "../../rules/days";
import type { Database } from "../../storage/database";
import { bodyWeights } from "../../storage/tables";
import { CompositionChart } from "./CompositionChart";
import { SettingsTitle } from "./SettingsForm";
import { clockTime, kg, longDay, shortDay, texts } from "./texts";

const BETWEEN = " · ";

/** Only the weigh-ins that brought a composition. */
async function readComposition(data: Database, today: Day) {
  const weighIns = await data.all(bodyWeights, "fat_mass_kg is not null or muscle_mass_kg is not null");
  return { composition: compositionOf(weighIns, today) };
}

/** The body composition of the scale: an estimate, with no level, no target and no advice (ADR 0058). */
function Values({ composition: { last, recent, charts } }: { composition: Composition }) {
  const percent = bodyWeightFatPercent(last);
  const items = [
    { term: texts("Weight.Date"), value: texts("WeighIn.At", longDay(last.measuredOn), clockTime(last.measuredAt)) },
    { term: texts("Weight.Label"), value: texts("Weight.Kg", kg(last.weightKg)), num: true },
    ...(last.fatMassKg
      ? [
          {
            term: texts("Composition.Fat"),
            value: (
              <>
                <span className="nowrap">{texts("Weight.Kg", kg(last.fatMassKg))}</span>
                {BETWEEN}
                <span className="nowrap">{texts("Composition.Percent", String(percent))}</span>
              </>
            ),
            num: true,
          },
        ]
      : []),
    ...(last.muscleMassKg
      ? [{ term: texts("Composition.Muscle"), value: texts("Weight.Kg", kg(last.muscleMassKg)), num: true }]
      : []),
  ];
  return (
    <>
      <p>{texts("Composition.Estimate")}</p>
      <section className="card stack-sm reflow" aria-labelledby="h-last">
        <h2 className="item-title" id="h-last">
          {texts("Composition.Last")}
        </h2>
        <DefinitionList items={items} />
      </section>
      {recent.length >= 2 && (
        <>
          <h2>{texts("Composition.Days")}</h2>
          {charts.map(({ mass, points, chart }) => {
            const name = texts(mass === "fat" ? "Composition.Fat" : "Composition.Muscle");
            const [first, latest] = [points[0], points.at(-1)];
            if (!first || !latest) return null;
            const day = (at: string) => shortDay(at.slice(0, 10));
            return (
              <section key={mass} className="card stack-sm" aria-labelledby={`h-${mass}`}>
                <h3 className="item-title" id={`h-${mass}`}>
                  {texts("Composition.Chart.Title", name)}
                </h3>
                <CompositionChart
                  drawing={chart}
                  description={texts(
                    "Composition.Chart.Description",
                    name,
                    day(first.at),
                    day(latest.at),
                    kg(first.kg),
                    kg(latest.kg),
                  )}
                  latest={texts("Weight.KgOn", kg(latest.kg), day(latest.at))}
                />
              </section>
            );
          })}
          <details className="stack-sm">
            <summary className="btn btn-block">{texts("Composition.All")}</summary>
            {/* At a large text the table is wider than the screen: it scrolls alone, with the keyboard too. */}
            {/* biome-ignore lint/a11y/noNoninteractiveTabindex: a region that scrolls is reached to scroll it. */}
            <section className="card table-scroll" aria-label={texts("Composition.Table")} tabIndex={0}>
              <table className="sets">
                <caption className="visually-hidden">{texts("Composition.Table")}</caption>
                <thead>
                  <tr>
                    <th scope="col">{texts("Weight.Date")}</th>
                    <th scope="col">{texts("Composition.Fat")}</th>
                    <th scope="col">{texts("Composition.Muscle")}</th>
                  </tr>
                </thead>
                <tbody>
                  {recent.map((weighIn) => (
                    <tr key={weighIn.id}>
                      <td className="num nowrap">{shortDay(weighIn.measuredOn)}</td>
                      <td className="num nowrap">{weighIn.fatMassKg && texts("Weight.Kg", kg(weighIn.fatMassKg))}</td>
                      <td className="num nowrap">
                        {weighIn.muscleMassKg && texts("Weight.Kg", kg(weighIn.muscleMassKg))}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          </details>
        </>
      )}
    </>
  );
}

function CompositionPage() {
  const read = useData(readComposition, useToday());
  const empty = read !== undefined && !read.composition;
  useEffect(() => {
    if (empty) openInPlace((address) => address === "/profile/composition", "/profile");
  }, [empty]);
  return (
    <div className="stack">
      <SettingsTitle title={texts("Composition.Title")} />
      {read?.composition && <Values composition={read.composition} />}
    </div>
  );
}

export default page("/profile/composition", CompositionPage);
