import { type PrRetestsTraining, prRetestsOf } from "../../src/rules/pr-retests";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import { retestCandidatesMonths } from "../../src/rules/retest-candidates";
import { compare } from "../comparison/compare";

interface Input {
  records: RepMaxRecord[];
  trained: PrRetestsTraining[];
  today: string;
}

compare("pr-retests", ({ records, trained, today }: Input) =>
  prRetestsOf(records, trained, today).map((candidate) => ({
    candidate,
    months: retestCandidatesMonths(candidate, today),
  })),
);
