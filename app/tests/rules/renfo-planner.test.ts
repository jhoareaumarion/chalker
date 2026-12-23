import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { PRESCRIPTION_POWER, PRESCRIPTION_STRENGTH, prescriptionEquals } from "../../src/rules/renfo-planner";

it("two prescriptions with the same values are equal, as two records of C#", () => {
  expect(prescriptionEquals(PRESCRIPTION_POWER, { ...PRESCRIPTION_POWER, loadShare: Decimal.of("0.650") })).toBe(true);
  expect(prescriptionEquals(PRESCRIPTION_POWER, PRESCRIPTION_STRENGTH)).toBe(false);
  for (const [name, value] of Object.entries(PRESCRIPTION_POWER)) {
    const other = typeof value === "number" ? value + 1 : typeof value === "boolean" ? !value : value.plus(1);
    expect(prescriptionEquals(PRESCRIPTION_POWER, { ...PRESCRIPTION_POWER, [name]: other }), name).toBe(false);
  }
});
