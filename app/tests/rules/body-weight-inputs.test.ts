import { bodyWeightInputRead, bodyWeightInputValidate } from "../../src/rules/body-weight";
import type { Day } from "../../src/rules/days";
import { compare } from "../comparison/compare";

interface Input {
  weight: string | null;
  measuredOn: Day | null;
  today: Day;
}

compare("body-weight-inputs", ({ weight, measuredOn, today }: Input) => ({
  read: bodyWeightInputRead(weight),
  ...bodyWeightInputValidate(weight, measuredOn, today),
}));
