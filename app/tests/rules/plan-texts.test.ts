import { expect, it } from "vitest";
import planText from "../../src/texts/planText.fr.json";
import { compare, inputs } from "../comparison/compare";
import { skillCatalogue } from "../comparison/made-up";

interface Input {
  keys: string[];
}

compare("plan-texts", ({ keys }: Input) => keys.map((key) => (planText as Record<string, string>)[key]));

it("every text of a proposal is compared", () => {
  expect((inputs("plan-texts").get("planText") as Input).keys).toEqual(Object.keys(planText));
});

it("every instruction of a regression has its text", () => {
  for (const { instruction } of skillCatalogue.all.flatMap((s) => s.regressions)) {
    if (instruction !== null) expect(Object.keys(planText)).toContain(`Plan.Regression.${instruction}`);
  }
});
