import { frenchNumber } from "../rules/french";
import type { EffortZone } from "../rules/one-rep-maxes";
import type { PrAttempt, PrSetKind } from "../rules/pr-attempts";
import { prChartLegend, prChartRender } from "../rules/pr-chart";
import { componentTexts } from "../texts/texts";

export interface LoadChartProps {
  /** The sets of a lift, with the rests between them; it has a set at least. */
  attempt: PrAttempt;
  /** « Back squat », for a screen reader. */
  lift: string;
}

const zoneLooks: Record<EffortZone, string> = {
  inReserve: "lc-effort-reserve",
  nearMax: "lc-effort-near",
  beyondMax: "lc-effort-beyond",
};

const pointLooks: Record<PrSetKind, { look: string; r: number }> = {
  warmup: { look: "lc-pt lc-pt-warmup", r: 4.5 },
  attempt: { look: "lc-pt", r: 4.5 },
  target: { look: "lc-pt lc-target", r: 6 },
  extra: { look: "lc-pt lc-pt-warmup lc-pt-open", r: 4.5 },
  example: { look: "lc-pt lc-pt-warmup lc-pt-open", r: 4.5 },
};

const kinds = {
  warmup: "Chart.Kind.Warmup",
  attempt: "Chart.Kind.Attempt",
  target: "Chart.Kind.Target",
  extra: "Chart.Kind.Extra",
  example: "Chart.Kind.Example",
} as const;

const legends = {
  warmup: "Chart.Legend.Warmup",
  attempt: "Chart.Legend.Work",
  target: "Chart.Legend.Target",
  extra: "Chart.Legend.Extra",
  example: "Chart.Legend.Example",
  record: "Chart.Legend.Pr",
  estimate: "Chart.Legend.Estimate",
  start: "Chart.Legend.Start",
} as const;

const references = { record: "Chart.Pr", start: "Chart.Start", estimate: "Chart.Estimate" } as const;

/** A coordinate with one decimal, as the site writes them. */
const n = (value: number) => value.toFixed(1);

const points = (line: readonly { x: number; y: number }[]) => line.map(({ x, y }) => `${n(x)},${n(y)}`).join(" ");

/** The loads of a lift over time: a point a set, the gap between two the rest, then what each kind of point is. */
export function LoadChart({ attempt, lift }: LoadChartProps) {
  const chart = prChartRender(attempt);
  const kg = (load: PrAttempt["sets"][number]["loadKg"]) => frenchNumber(load, "0.##");
  const basis = attempt.basis === "record" || attempt.basis === "start" ? attempt.basis : "estimate";
  const sets = attempt.sets.map((s) => `${s.reps} × ${kg(s.loadKg)} kg`).join(", ");
  const reference = attempt.referenceKg
    ? ` ${componentTexts(basis === "start" ? "Chart.Start.Description" : references[basis], kg(attempt.referenceKg))}.`
    : "";
  return (
    <>
      <svg
        className="load-chart"
        viewBox="0 0 320 200"
        role="img"
        aria-label={componentTexts("Chart.Description", lift, sets) + reference}
      >
        {chart.zones.map(({ zone, y, height }) => (
          <rect key={y} className={`lc-zone ${zoneLooks[zone]}`} x={34} y={n(y)} width={276} height={n(height)} />
        ))}
        {chart.ticks.map(({ value, y }) => (
          <g key={value}>
            <line className="lc-grid" x1={34} x2={310} y1={n(y)} y2={n(y)} />
            <text className="lc-tick" x={28} y={n(y + 4)} textAnchor="end">
              {value}
            </text>
          </g>
        ))}
        {chart.minutes.map(({ minute, x }) => (
          <text key={minute} className="lc-tick" x={n(x)} y={186} textAnchor="middle">
            {minute}
          </text>
        ))}
        <text className="lc-tick" x={310} y={198} textAnchor="end">
          {componentTexts("Chart.Minutes")}
        </text>
        <text className="lc-tick" x={28} y={10} textAnchor="end">
          {componentTexts("Chart.Kg")}
        </text>
        {chart.reference && (
          <>
            <line className="lc-pr" x1={34} x2={310} y1={n(chart.reference.y)} y2={n(chart.reference.y)} />
            <text className="lc-label" x={38} y={n(chart.reference.labelY)}>
              {componentTexts(references[basis], kg(chart.reference.loadKg))}
            </text>
          </>
        )}
        {chart.solid.length > 0 && <polyline className="lc-line" points={points(chart.solid)} />}
        {chart.open.length > 0 && <polyline className="lc-line lc-line-open" points={points(chart.open)} />}
        {chart.points.map(({ x, y, set, kind, minute }, i) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: two sets may be the same.
          <circle key={i} className={pointLooks[kind].look} cx={n(x)} cy={n(y)} r={pointLooks[kind].r}>
            <title>
              {componentTexts(
                "Chart.Point",
                String(set.reps),
                kg(set.loadKg),
                componentTexts(kinds[kind]),
                minuteSaid(minute),
              )}
            </title>
          </circle>
        ))}
        {chart.target && (
          <text className="lc-label lc-label-target" x={n(chart.target.x)} y={n(chart.target.y)} textAnchor="end">
            {componentTexts("Chart.Target", kg(chart.target.loadKg))}
          </text>
        )}
      </svg>
      <ul className="lc-legend">
        {prChartLegend(attempt).map((key) => (
          <li key={key}>
            <Key of={key} />
            {componentTexts(legends[key])}
          </li>
        ))}
      </ul>
    </>
  );
}

/** « 0.# » of the site. */
const minuteSaid = (minute: number) => String(Math.round(minute * 10) / 10).replace(".", ",");

function Key({ of }: { of: keyof typeof legends }) {
  return (
    <svg className="lc-key" viewBox="0 0 16 16" aria-hidden="true" focusable="false">
      {of === "record" || of === "estimate" || of === "start" ? (
        <line className="lc-pr" x1={0} x2={16} y1={8} y2={8} />
      ) : (
        <circle className={pointLooks[of].look} cx={8} cy={8} r={of === "target" ? 5.5 : 4.5} />
      )}
    </svg>
  );
}
