import { prRulesCurrentPr, prRulesDisplayOrder, prRulesOnEntry, prRulesPrsAtTheirDate } from "../../src/rules/pr-rules";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import { compare } from "../comparison/compare";

compare("pr-rules", ({ records }: { records: RepMaxRecord[] }) => ({
  order: prRulesDisplayOrder(records),
  current: prRulesCurrentPr(records),
  prsAtTheirDate: prRulesPrsAtTheirDate(records),
  outcomes: records.map((record) => prRulesOnEntry(record, records)),
}));
