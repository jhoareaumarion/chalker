import type { Decimal } from "../../src/rules/decimal";
import { oneRepMax } from "../../src/rules/one-rep-maxes";
import type { RepMaxRecord } from "../../src/rules/pr-rules";
import { compare } from "../comparison/compare";

interface Input {
  liftId: string;
  records: RepMaxRecord[];
  ratios: Record<string, Decimal>;
  asOf: string;
}

compare("one-rep-maxes", ({ liftId, records, ratios, asOf }: Input) => oneRepMax(liftId, records, ratios, asOf));
