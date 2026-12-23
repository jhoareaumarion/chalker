import type { Day } from "../../src/rules/days";
import type { Night } from "../../src/rules/night";
import { roundToEven } from "../../src/rules/round";
import { nightsWeekMeanSeconds, trendsLastNights, trendsNights, trendsSleep } from "../../src/rules/trends";
import { compare } from "../comparison/compare";

// The gaps of the RMSSD go through Math.log and Math.exp: to 9 decimals. The rest is the same.
compare("night-trends", ({ nights, today, zone }: { nights: Night[]; today: Day; zone: string }) => {
  const lastNights = trendsLastNights(nights, today);
  return {
    gaps: trendsNights(nights, today).map((point) => ({
      ...point,
      rmssd: point.rmssd === null ? null : roundToEven(point.rmssd * 1e9) / 1e9 + 0,
    })),
    lastNights,
    meanSeconds: lastNights && nightsWeekMeanSeconds(lastNights),
    sleep: trendsSleep(nights, today, zone),
  };
});
