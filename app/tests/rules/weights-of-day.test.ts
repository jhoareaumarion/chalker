import type { BodyWeight } from "../../src/rules/body-weight";
import { addDays, type Day } from "../../src/rules/days";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import {
  weightOfDayCurve,
  weightOfDayFirst,
  weightOfDayIsEmpty,
  weightOfDayOf,
  weightOfDayOn,
  weightOfDayRatioOf,
} from "../../src/rules/weight-of-day";
import { weightSincePrOf } from "../../src/rules/weight-since-pr";
import { compare } from "../comparison/compare";

interface Input {
  weights: BodyWeight[];
  pr: RepMaxRecord;
  records: RepMaxRecord[];
  today: Day;
  from: Day;
}

compare("weights-of-day", ({ weights, pr, records, today, from }: Input) => {
  const ofDay = weightOfDayOf(weights);
  return {
    isEmpty: weightOfDayIsEmpty(ofDay),
    first: weightOfDayFirst(ofDay),
    on: weightOfDayOn(ofDay, today),
    curve: weightOfDayCurve(ofDay, from, addDays(today, 3)),
    ratio: weightOfDayRatioOf(ofDay, pr),
    sincePr: weightSincePrOf(ofDay, pr, records, today),
  };
});
