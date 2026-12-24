import { catalogues } from "../../catalogues";
import type { EffortPillProps } from "../../components/EffortPill";
import type { LiftMaxProps } from "../../components/LiftMax";
import type { PrescriptionDifference } from "../../rules/benchmark-prescription";
import type { Day } from "../../rules/days";
import { type PartText, partTextKilograms } from "../../rules/part-text";
import { partTextWords } from "../../rules/part-text-differences";
import { sessionDateHeading } from "../../rules/session-date";
import type { LiftMaxView } from "../../rules/session-maxes";
import { type SetEffortView, setEffortViewRounded } from "../../rules/set-effort-view";
import muscles from "../../texts/muscles.fr.json";
import sessions from "../../texts/sessions.fr.json";
import { partTexts, reader, skillsetName } from "../../texts/texts";

/** The texts of the pages of the sessions, by the keys of the site. */
export const sessionTexts = reader(sessions);

/** The names of the muscles, as `muscleCardOf` asks for them. */
export const muscleTexts = reader<string>(muscles);

/** What the rules write the parts of a session with. */
export const partWords: PartText = {
  text: partTexts,
  skillsetName,
  warmupEnabled: true,
  skills: catalogues.skills,
  benchmarks: catalogues.benchmarks,
  movements: catalogues.movements,
};

const ZONES = { inReserve: "reserve", nearMax: "near", beyondMax: "beyond" } as const;

/** How heavy a set is, as its pill shows it. */
export const pillOf = ({ zone, percent }: SetEffortView): EffortPillProps => ({ effort: ZONES[zone], percent });

const SOURCES = {
  recorded: "Effort.Source.Recorded",
  fromThreeRepMax: "Effort.Source.FromThreeRepMax",
  fromFiveRepMax: "Effort.Source.FromFiveRepMax",
} as const;

/** _LiftMax.cshtml: the 1RM beside a lift, « 121 kg », and « (3RM) » or « (1RM Front squat) » when it is estimated. */
export function maxShown({ max: { loadKg, source, converted }, convertedFrom }: LiftMaxView): LiftMaxProps {
  const max = partTextKilograms(partWords, setEffortViewRounded(loadKg));
  if (source === "recorded" && !converted) return { max };
  const from = sessionTexts(SOURCES[source]);
  return {
    max,
    estimatedFrom: converted
      ? sessionTexts("Effort.SourceConverted", from, convertedFrom)
      : sessionTexts("Effort.SourceOwn", from),
  };
}

/** « Jeu. 3 déc. 2026 ». */
export const dateShown = (day: Day) => sessionDateHeading(day, partTexts("List.Date"));

const DIFFERENCES = {
  duration: "Diff.Duration",
  timeCap: "Diff.TimeCap",
  intervalSeconds: "Diff.IntervalSeconds",
  intervalCount: "Diff.IntervalCount",
  times: "Diff.Times",
  movement: "Diff.Movement",
  sets: "Diff.Sets",
  reps: "Diff.Reps",
  load: "Diff.Load",
  quantity: "Diff.Quantity",
  added: "Diff.Added",
  removed: "Diff.Removed",
} as const;

/** « La durée. La charge du Thruster. »: one sentence per difference of an attempt from its benchmark. */
export const differenceSentences = (differences: readonly PrescriptionDifference[]) =>
  differences
    .map(partTextWords)
    .map(({ key, movement }) => sessionTexts(DIFFERENCES[key], ...(movement === null ? [] : [movement])))
    .join(" ");
