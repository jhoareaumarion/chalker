interface Point {
  x: number;
  y: number;
}

export interface HeartRateChartProps {
  /** Read in place of the drawing: « Fréquence cardiaque de 18:05 à 18:57 : moyenne 131 bpm… ». */
  name: string;
  /** The zones behind the line, from zone 1; none when the watch gave none. */
  bands: readonly { zone: number; y: number; height: number }[];
  /** The bpm beside the lines across. */
  ticks: readonly { y: number; value: number }[];
  /** The times under it: « 18:05 ». */
  times: readonly { x: number; time: string }[];
  /** Cut where the watch measured nothing. */
  lines: readonly (readonly Point[])[];
  /** The highest point, with its name: « Max 184 bpm, à 18:41 ». Not at the wrist. */
  peak?: (Point & { name: string }) | undefined;
}

const LEFT = 26;
const RIGHT = 272;

const place = (value: number) => value.toFixed(1);

/** The heart rate during a workout, in a box of 290 by 136: heartRateChartRender of src/rules gives the places. */
export function HeartRateChart({ name, bands, ticks, times, lines, peak }: HeartRateChartProps) {
  return (
    <svg className="load-chart" viewBox="0 0 290 136" role="img" aria-label={name}>
      {bands.map(({ zone, y, height }) => (
        <g key={zone}>
          <rect
            className={`hr-band hr-band-${zone}`}
            x={LEFT}
            y={place(y)}
            width={RIGHT - LEFT}
            height={place(height)}
          />
          <text className="lc-tick" x="276" y={place(y + height / 2 + 4)}>{`Z${zone}`}</text>
        </g>
      ))}
      {ticks.map(({ y, value }) => (
        <g key={value}>
          <line className="lc-grid" x1={LEFT} x2={RIGHT} y1={place(y)} y2={place(y)} />
          <text className="lc-tick" x="20" y={place(y + 4)} textAnchor="end">
            {value}
          </text>
        </g>
      ))}
      {times.map(({ x, time }) => (
        <text key={x} className="lc-tick" x={place(x)} y="133" textAnchor="middle">
          {time}
        </text>
      ))}
      {lines.map((line) => (
        <polyline
          key={line[0]?.x}
          className="lc-line"
          points={line.map(({ x, y }) => `${place(x)},${place(y)}`).join(" ")}
        />
      ))}
      {peak && (
        <circle className="lc-pt" cx={place(peak.x)} cy={place(peak.y)} r="4.5">
          <title>{peak.name}</title>
        </circle>
      )}
    </svg>
  );
}
