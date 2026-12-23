import {
  ATHLETE_BARS,
  ATHLETE_COUNTDOWNS,
  ATHLETE_MAX_HEIGHT_CM,
  ATHLETE_MIN_HEIGHT_CM,
  ATHLETE_PART_RESTS,
  type Athlete,
  athleteChooseBar,
  athleteChooseCountdown,
  athleteChooseDefaults,
  athleteChooseGarminSensor,
  athleteChooseHeight,
  athleteChoosePartRest,
  athleteChoosePolarSensor,
  athleteChooseSex,
  athleteChooseWeeklyTarget,
  athleteDefaultFor,
  athleteInMyOrder,
  athleteMoveSkillset,
  athleteShowWeightWithPrs,
  newAthlete,
} from "../../src/rules/athlete";
import type { Decimal } from "../../src/rules/decimal";
import type { Sex } from "../../src/rules/sex";
import type { StandardKind } from "../../src/rules/standards";
import { compare } from "../comparison/compare";
import { skillCatalogue } from "../comparison/made-up";

interface Input {
  rule: string;
  athlete: Athlete;
  value: unknown;
}

// `Regularity.MinTarget` and `MaxTarget`, until the port of `Regularity` gives them.
const TARGETS = { min: 1, max: 7 };

compare("athletes", ({ rule, athlete, value }: Input) => {
  const number = value as number;
  const { skillsets } = skillCatalogue;
  switch (rule) {
    case "new":
      return newAthlete();
    case "constants":
      return {
        countdowns: ATHLETE_COUNTDOWNS,
        partRests: ATHLETE_PART_RESTS,
        bars: ATHLETE_BARS,
        minHeightCm: ATHLETE_MIN_HEIGHT_CM,
        maxHeightCm: ATHLETE_MAX_HEIGHT_CM,
      };
    case "countdown":
      return athleteChooseCountdown(athlete, number);
    case "partRest":
      return athleteChoosePartRest(athlete, number);
    case "bar":
      return athleteChooseBar(athlete, number);
    case "weeklyTarget":
      return athleteChooseWeeklyTarget(athlete, value as number | null, TARGETS);
    case "height":
      return athleteChooseHeight(athlete, value as number | null);
    case "sex":
      return athleteChooseSex(athlete, value as Sex);
    case "showWeightWithPrs":
      return athleteShowWeightWithPrs(athlete, value as boolean);
    case "polarSensor":
      return athleteChoosePolarSensor(athlete, value as string | null);
    case "garminSensor":
      return athleteChooseGarminSensor(athlete, value as string | null);
    case "defaults": {
      const { boxCm, dumbbellKg, kettlebellKg } = value as Record<string, Decimal>;
      const chosen = athleteChooseDefaults(athlete, boxCm as Decimal, dumbbellKg as Decimal, kettlebellKg as Decimal);
      const kinds: StandardKind[] = ["box", "dumbbell", "kettlebell"];
      return (
        chosen && {
          athlete: chosen,
          defaultFor: kinds.map((kind) => ({ kind, value: athleteDefaultFor(chosen, kind) })),
        }
      );
    }
    case "order":
      return athleteInMyOrder(athlete, skillsets).map((s) => s.key);
    case "move": {
      const { key, step } = value as { key: string; step: number };
      return athleteMoveSkillset(athlete, skillsets, key, step);
    }
    default:
      throw new Error(`No rule ${rule}`);
  }
});
