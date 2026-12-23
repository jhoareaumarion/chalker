import type { Decimal } from "../../src/rules/decimal";
import { frenchNumber } from "../../src/rules/french";
import { compare } from "../comparison/compare";

type Format = Parameters<typeof frenchNumber>[1];

compare("french-numbers", ({ value, formats }: { value: Decimal; formats: Format[] }) =>
  formats.map((format) => frenchNumber(value, format)),
);
