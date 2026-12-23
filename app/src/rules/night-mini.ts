import type { Day } from "./days";
import type { LastNight } from "./night-bands";
import type { Bar } from "./trend-charts";

// NightMini.cs: where the charts of the card before a session draw. The screen writes the times and the letters.

/** A gauge from below the value and the usual ones to above them, in a view box of 200 by 24. */
export interface NightGauge {
  readonly band: { readonly x: number; readonly width: number };
  readonly value: number;
}

export function nightMiniBand(value: number, low: number, high: number): NightGauge {
  const from = Math.floor((Math.min(value, low) * 0.9) / 5) * 5;
  const to = Math.max(Math.ceil((Math.max(value, high) * 1.1) / 5) * 5, from + 5);
  const x = (v: number) => 2 + ((v - from) / (to - from)) * 196;
  return { band: { x: x(low), width: x(high) - x(low) }, value: x(value) };
}

// The clock of the nights in minutes from noon: 22:00 to 10:00, a line every 4 hours.
const FROM = 600;
const TO = 1320;
const STEP = 240;

export interface NightBars {
  /** `minutes` are from noon, as in `NightSpan`. */
  readonly ticks: readonly { readonly minutes: number; readonly y: number }[];
  /** The usual bedtime and wake-up. */
  readonly usual: { readonly y: number; readonly height: number };
  /** Oldest first; a night without a duration has none. */
  readonly bars: readonly NightBar[];
}

export interface NightBar extends Bar {
  readonly wakeDate: Day;
  /** Last night: its bedtime and its wake-up are written, in minutes from noon. */
  readonly times: { readonly bed: NightBarTime; readonly wake: NightBarTime } | null;
}

export interface NightBarTime {
  readonly minutes: number;
  readonly y: number;
}

/** The last 7 nights as bars from bedtime to wake-up, in a view box of 194 by 104 from x = 8. */
export function nightMiniBars(night: LastNight): NightBars {
  const y = (minutes: number) => 14 + (Math.min(Math.max(minutes, FROM), TO) - FROM) * 0.1;
  return {
    ticks: Array.from({ length: (TO - FROM) / STEP + 1 }, (_, i) => FROM + i * STEP).map((minutes) => ({
      minutes,
      y: y(minutes),
    })),
    usual: { y: y(night.usualBed), height: y(night.usualWake) - y(night.usualBed) },
    bars: night.week.flatMap((span, i) => {
      if (!span) return [];
      const top = y(span.bed);
      const bottom = y(span.wake);
      const times =
        i === night.week.length - 1
          ? { bed: { minutes: span.bed, y: top - 3 }, wake: { minutes: span.wake, y: bottom + 10 } }
          : null;
      return [{ x: 32 + 24 * i, y: top, width: 18, height: Math.max(bottom - top, 1), wakeDate: span.wakeDate, times }];
    }),
  };
}
