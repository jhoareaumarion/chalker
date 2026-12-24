import { frenchDay } from "../../rules/french";
import type { NightBand } from "../../rules/night-bands";
import { type NightBars, nightMiniBand } from "../../rules/night-mini";
import { nightPrepClock } from "../../rules/night-prep";
import { texts } from "./words";

// The small charts of « Avant ta séance » (NightMini.cs). What they show is said in words beside them, and in their name.

const n = (value: number) => String(Math.round(value * 10) / 10);

/** « 23h10 », « 6h »: a time given in minutes from noon. */
export function clockText(fromNoon: number): string {
  const { hours, minutes } = nightPrepClock(fromNoon);
  return minutes === 0
    ? texts("Prep.Hours.Round", String(hours))
    : texts("Prep.Hours", String(hours), String(minutes).padStart(2, "0"));
}

/** A value on the band of the usual ones. */
export function BandChart({ band: { value, low, high }, name }: { band: NightBand; name: string }) {
  const { band, value: x } = nightMiniBand(value, low, high);
  return (
    <svg className="prep-mini" viewBox="0 0 200 24" role="img" aria-label={name}>
      <rect className="prep-track" x="2" y="6" width="196" height="12" rx="6" />
      <rect className="prep-band" x={n(band.x)} y="6" width={n(band.width)} height="12" />
      <circle className="lc-pt" cx={n(x)} cy="12" r="8" />
    </svg>
  );
}

/** The last nights, from bedtime to wake-up, on the usual window. */
export function BarsChart({ bars: { ticks, usual, bars }, name }: { bars: NightBars; name: string }) {
  return (
    <svg className="prep-mini prep-bars" viewBox="8 0 194 104" role="img" aria-label={name}>
      {ticks.map(({ minutes, y }) => (
        <g key={minutes}>
          <path className="prep-grid" d={`M30 ${n(y)}H200`} />
          <text className="prep-axis" x="27" y={n(y + 3)}>
            {clockText(minutes)}
          </text>
        </g>
      ))}
      <rect className="prep-usual-band" x="30" y={n(usual.y)} width="170" height={n(usual.height)} />
      {bars.map(({ x, y, width, height, wakeDate, times }) => (
        <g key={wakeDate}>
          <rect
            className={times ? "prep-bar prep-bar-last" : "prep-bar"}
            x={x}
            y={n(y)}
            width={width}
            height={n(height)}
            rx="3"
          />
          <text className="prep-axis prep-day" x={x + 9} y="100">
            {frenchDay(wakeDate, "dddd").charAt(0).toUpperCase()}
          </text>
          {times &&
            [times.bed, times.wake].map((time) => (
              <text key={time.y} className="prep-axis prep-bar-time" x={x + 9} y={n(time.y)}>
                {clockText(time.minutes)}
              </text>
            ))}
        </g>
      ))}
    </svg>
  );
}
