import type { Day } from "../../src/rules/days";
import { loadTrendCurrent, loadTrendGap, type TrendSession, trendsLoad } from "../../src/rules/trends";
import { compare } from "../comparison/compare";

compare(
  "load-trends",
  ({ sessions, today, firstDone }: { sessions: TrendSession[]; today: Day; firstDone: Day | null }) => {
    const trend = trendsLoad(sessions, today, firstDone);
    return { trend, current: loadTrendCurrent(trend), gap: loadTrendGap(trend) };
  },
);
