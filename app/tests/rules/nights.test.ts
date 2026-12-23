import { type Night, nightDraw, nightRedraw } from "../../src/rules/night";
import { compare } from "../comparison/compare";

compare("nights", ({ night, ...n }: { night: Night } & Omit<Night, "id">) => {
  const values = [n.sourceIds, n.startsAt, n.endsAt, n.durationSeconds, n.meanRmssd, n.meanHeartRate] as const;
  return { drawn: nightDraw(n.provider, n.wakeDate, ...values, () => "new"), redrawn: nightRedraw(night, ...values) };
});
