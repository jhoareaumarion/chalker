import type { Day } from "../../src/rules/days";
import type { Night } from "../../src/rules/night";
import { type NightBand, nightBandsFollowed, nightBandsRead, nightBandsWait } from "../../src/rules/night-bands";
import { roundToEven } from "../../src/rules/round";
import { compare } from "../comparison/compare";

const round = (value: number) => roundToEven(value * 1e9) / 1e9 + 0;

const rounded = ({ value, gap, low, high, deviations }: NightBand): NightBand => ({
  value: round(value),
  gap: round(gap),
  low: round(low),
  high: round(high),
  deviations: round(deviations),
});

// The RMSSD goes through Math.log and Math.exp: to 9 decimals. The heart rate and what is concluded are the same.
compare("night-readings", ({ nights, today, zone }: { nights: Night[]; today: Day; zone: string }) => {
  const reading = nightBandsRead(nights, today, zone);
  return {
    reading: reading && { ...reading, rmssd: rounded(reading.rmssd) },
    wait: nightBandsWait(nights, today),
    followed: nightBandsFollowed(nights, today),
  };
});
