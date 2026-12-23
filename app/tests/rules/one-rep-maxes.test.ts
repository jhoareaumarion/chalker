import type { Decimal } from "../../src/rules/decimal";
import { oneRepMaxesOf } from "../../src/rules/one-rep-maxes";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import { compare } from "../comparison/compare";

interface Input {
  liftId: string;
  records: RepMaxRecord[];
  ratios: Record<string, Decimal>;
  asOf: string;
}

compare("one-rep-maxes", ({ liftId, records, ratios, asOf }: Input) => oneRepMaxesOf(liftId, records, ratios, asOf));
