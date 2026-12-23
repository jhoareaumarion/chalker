import type { Day } from "../../src/rules/days";
import { regularityMet, regularityOf, regularityTargetReached } from "../../src/rules/regularity";
import { compare } from "../comparison/compare";

interface Input {
  doneDates: Day[];
  today: Day;
  target: number | null;
  firstDone: Day | null;
}

compare("regularities", ({ doneDates, today, target, firstDone }: Input) => {
  const regularity = regularityOf(doneDates, today, target, firstDone);
  return { regularity, met: regularityMet(regularity), reached: regularityTargetReached(regularity) };
});
