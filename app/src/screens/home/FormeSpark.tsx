import type { ReactNode } from "react";
import { type FormeBars, formeChartsLoad, formeChartsRmssd, formeChartsSleep } from "../../rules/forme-charts";
import type { NightBand } from "../../rules/night-bands";
import type { LoadTrend, NightsWeek } from "../../rules/trends";

// The small charts of the tiles of « Forme ». A drawing only: the figure is in the text of the tile.

const n = (value: number) => value.toFixed(1);

function Spark({ children }: { children: ReactNode }) {
  return (
    <svg className="kpi-spark" viewBox="0 0 100 24" preserveAspectRatio="none" aria-hidden="true" focusable="false">
      {children}
    </svg>
  );
}

function Bars({ drawing: { bars, line }, kind, fixed }: { drawing: FormeBars; kind: string; fixed?: boolean }) {
  return (
    <Spark>
      {bars.map(({ x, y, width, height, isLast }) => (
        <rect
          key={x}
          className={isLast ? `${kind}-last` : kind}
          x={n(x)}
          y={n(y)}
          width={n(width)}
          height={n(height)}
          rx="1.5"
          vectorEffect={fixed ? "non-scaling-stroke" : undefined}
        />
      ))}
      {line !== null && <path className="kpi-mean" d={`M0 ${n(line)}H100`} vectorEffect="non-scaling-stroke" />}
    </Spark>
  );
}

export const LoadSpark = ({ trend }: { trend: LoadTrend }) => (
  <Bars drawing={formeChartsLoad(trend)} kind="kpi-bar" fixed />
);

export const SleepSpark = ({ week }: { week: NightsWeek }) => <Bars drawing={formeChartsSleep(week)} kind="kpi-sbar" />;

export function RmssdSpark({ week, usual }: { week: NightsWeek; usual: NightBand }) {
  const { band, lines } = formeChartsRmssd(week, usual);
  const path = lines.map((line) => `M${line.map(({ x, y }) => `${n(x)} ${n(y)}`).join(" L")}`).join(" ");
  return (
    <Spark>
      <rect
        className="kpi-band"
        x="0"
        y={n(band.y)}
        width="100"
        height={n(band.height)}
        vectorEffect="non-scaling-stroke"
      />
      <path className="kpi-line" d={path} vectorEffect="non-scaling-stroke" />
    </Spark>
  );
}
