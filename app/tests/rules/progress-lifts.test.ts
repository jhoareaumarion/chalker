import type { BodyWeight } from "../../src/rules/body-weight";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import { compareText } from "../../src/rules/strings";
import { progressOf } from "../../src/rules/weight-beside";
import { weightOfDayOf } from "../../src/rules/weight-of-day";
import { compare } from "../comparison/compare";

compare("progress-lifts", ({ weights, records }: { weights: BodyWeight[]; records: RepMaxRecord[] }) =>
  progressOf(records, weightOfDayOf(weights)).cards.map(({ movementId, series }) => ({
    movementId,
    records: series.flatMap(({ lines }) => lines.map(({ record }) => record.id)).sort(compareText),
  })),
);
