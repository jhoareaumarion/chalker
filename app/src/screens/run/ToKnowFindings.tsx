import { AdviceFinding } from "../../components/AdviceFinding";
import type { Movements } from "../../rules/movement";
import type { TiredMuscles, ToKnow } from "../../rules/to-know";
import { trendChartsGap, trendChartsWhole } from "../../rules/trend-charts";
import muscles from "../../texts/muscles.fr.json";
import { reader } from "../../texts/texts";
import { texts } from "./words";

const muscleTexts = reader(muscles);

/** The muscles whose French name is feminine plural, and the one that is singular. */
const FEMININE = new Set(["erectors", "delts"]);
const SINGULAR = new Set(["lats"]);

/** « À savoir »: what is out of the ordinary beyond the nights, each in a sentence with its figures. */
export function ToKnowFindings({ findings, movements }: { findings: readonly ToKnow[]; movements: Movements }) {
  return (
    <ul className="prep-findings">
      {findings.map((finding) =>
        finding.kind === "muscles" ? (
          <AdviceFinding
            key={finding.kind}
            title={tiredTitle(finding)}
            facts={[texts("Prep.Muscles.Why", listed(finding.movements.map((id) => movements.get(id)?.name ?? "")))]}
          />
        ) : (
          <AdviceFinding
            key={finding.kind}
            title={texts("Prep.Load.Title")}
            facts={[texts("Prep.Load.Figures", trendChartsWhole(finding.load), trendChartsGap(finding.gap))]}
          />
        ),
      )}
    </ul>
  );
}

/** « Quadriceps et fessiers encore chargés », agreed with the names. */
function tiredTitle({ muscles: ids }: TiredMuscles) {
  const names = ids.map((id, i) => {
    const name = muscleTexts(`Muscle.${id}` as keyof typeof muscles);
    return i === 0 ? name : name.toLocaleLowerCase("fr-FR");
  });
  const agreed = ids.every((id) => FEMININE.has(id))
    ? "Prep.Muscles.Feminine"
    : ids.length === 1 && ids.every((id) => SINGULAR.has(id))
      ? "Prep.Muscles.One"
      : "Prep.Muscles.Many";
  return texts(agreed, listed(names));
}

/** « A, B et C ». */
function listed(names: readonly string[]) {
  const last = names.at(-1) ?? "";
  return names.length > 1 ? texts("Prep.And", names.slice(0, -1).join(", "), last) : last;
}
