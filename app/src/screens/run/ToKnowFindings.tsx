import { AdviceFinding } from "../../components/AdviceFinding";
import type { Movements } from "../../rules/movement";
import { nightPrepMs } from "../../rules/night-prep";
import type { TiredMuscles, ToKnow } from "../../rules/to-know";
import { trendChartsGap, trendChartsWhole } from "../../rules/trend-charts";
import muscles from "../../texts/muscles.fr.json";
import { reader } from "../../texts/texts";
import { hoursText, texts } from "./words";

const muscleTexts = reader(muscles);

/** The muscles whose French name is feminine plural, and the one that is singular. */
const FEMININE = new Set(["erectors", "delts"]);
const SINGULAR = new Set(["lats"]);

/** « À savoir »: what is out of the ordinary beyond the nights, each in a sentence with its figures. */
export function ToKnowFindings({ findings, movements }: { findings: readonly ToKnow[]; movements: Movements }) {
  return (
    <ul className="prep-findings">
      {findings.map((finding) => (
        <AdviceFinding key={finding.kind} {...said(finding, movements)} />
      ))}
    </ul>
  );
}

function said(finding: ToKnow, movements: Movements): { title: string; facts: readonly string[] } {
  switch (finding.kind) {
    case "muscles": {
      const worked = listed(finding.movements.map((id) => movements.get(id)?.name ?? ""));
      return {
        title: tiredTitle(finding),
        facts: [
          finding.title.length < finding.muscles.length
            ? texts("Prep.Muscles.Why.All", listed(muscleNames(finding.muscles)), worked)
            : texts("Prep.Muscles.Why", worked),
        ],
      };
    }
    case "shortNights":
      return {
        title: texts("Prep.ShortNights.Title", String(finding.seconds.length)),
        facts: [
          texts("Prep.ShortNights.Figures", listed(finding.seconds.map(hoursText)), hoursText(finding.usualSeconds)),
        ],
      };
    case "load":
      return {
        title: texts("Prep.Load.Title"),
        facts: [texts("Prep.Load.Figures", trendChartsWhole(finding.load), trendChartsGap(finding.gap))],
      };
    case "heartRate": {
      const [value, low, high] = [finding.value, finding.low, finding.high].map((bpm) => String(nightPrepMs(bpm))) as [
        string,
        string,
        string,
      ];
      return { title: texts("Prep.HeartRate.Title"), facts: [texts("Prep.HeartRate.Figures", value, low, high)] };
    }
  }
}

/** « Quadriceps et fessiers encore chargés », « Quadriceps, fessiers et 2 autres encore chargés », agreed with all. */
function tiredTitle({ muscles: ids, title }: TiredMuscles) {
  const names = muscleNames(title);
  const others = ids.length - title.length;
  if (others > 0) {
    names.push(others === 1 ? texts("Prep.Muscles.Others.One") : texts("Prep.Muscles.Others.Other", String(others)));
  }
  const agreed = ids.every((id) => FEMININE.has(id))
    ? "Prep.Muscles.Feminine"
    : ids.length === 1 && ids.every((id) => SINGULAR.has(id))
      ? "Prep.Muscles.One"
      : "Prep.Muscles.Many";
  return texts(agreed, listed(names));
}

/** The French names, as they are listed in a sentence. */
function muscleNames(ids: readonly string[]) {
  return ids.map((id, i) => {
    const name = muscleTexts(`Muscle.${id}` as keyof typeof muscles);
    return i === 0 ? name : name.toLocaleLowerCase("fr-FR");
  });
}

/** « A, B et C ». */
function listed(names: readonly string[]) {
  const last = names.at(-1) ?? "";
  return names.length > 1 ? texts("Prep.And", names.slice(0, -1).join(", "), last) : last;
}
