import { useId } from "react";
import { Alert } from "../../components/Alert";
import { type Figure, Figures } from "../../components/Figures";
import { HeartRateChart } from "../../components/HeartRateChart";
import { PartHeading } from "../../components/PartHeading";
import type { Rpe } from "../../components/RpeChip";
import { SessionRpe } from "../../components/SessionRpe";
import { ZoneList, type ZoneTime } from "../../components/ZoneList";
import { heartRateChartRender } from "../../rules/heart-rate-chart";
import { sessionLoadMinutes } from "../../rules/session-load";
import { type SessionRow, sessionRowDuration, sessionRowLoad } from "../../rules/session-rows";
import { watchBlockOf } from "../../rules/watch-block";
import { watchChartClock, watchChartName, watchChartPeak, watchHeartRate, watchLine } from "../../rules/watch-texts";
import type { Workout } from "../../rules/workout";
import { workoutViewOf } from "../../rules/workout-view";
import { sessionTexts } from "./words";

const SOURCES = { typed: "Effort.Source.Typed", watch: "Effort.Source.Watch", run: "Effort.Source.Run" } as const;

const PACES = {
  per100Metres: { label: "Watch.Pace", unit: "Watch.Pace.Per100Metres" },
  per500Metres: { label: "Watch.Pace", unit: "Watch.Pace.Per500Metres" },
  perKilometre: { label: "Watch.Pace", unit: "Watch.Pace.PerKilometre" },
  kilometresPerHour: { label: "Watch.Speed", unit: "Watch.Pace.KilometresPerHour" },
} as const;

export interface EffortCardProps {
  id: string;
  row: SessionRow;
  /** What the athlete says each watch measures with, by its brand. */
  sensors: Readonly<Record<string, string | null>>;
  zone: string;
}

/** How hard the session was: its rating, its load, and what the watch measured. */
export function EffortCard({ id, row, sensors, zone }: EffortCardProps) {
  const title = useId();
  const { rpe } = row.session;
  const load = sessionRowLoad(row);
  const duration = sessionRowDuration(row);
  return (
    <section className="card stack-sm" id={id} aria-labelledby={title}>
      <PartHeading id={title}>{sessionTexts("Detail.Section.Effort")}</PartHeading>
      {rpe === null ? <p className="muted">{sessionTexts("Effort.NoRpe")}</p> : <SessionRpe rpe={rpe as Rpe} />}
      {load !== null && duration && (
        <Figures
          items={[
            {
              term: sessionTexts("Effort.Load"),
              value: String(load),
              unit: sessionTexts("Effort.Load.Unit").trim(),
              hint: sessionTexts(
                "Effort.Load.Basis",
                String(rpe),
                String(sessionLoadMinutes(duration.seconds)),
                sessionTexts(SOURCES[duration.origin]),
              ),
            },
          ]}
        />
      )}
      {row.watch && <Watch workout={row.watch} sensor={sensors[row.watch.provider] ?? null} zone={zone} />}
    </section>
  );
}

function Watch({ workout, sensor, zone }: { workout: Workout; sensor: string | null; zone: string }) {
  const zonesTitle = useId();
  const block = watchBlockOf(workout, sensor);
  const view = workoutViewOf(workout, zone);
  const chart = heartRateChartRender(workout, zone);
  const heartRate = watchHeartRate(sessionTexts, block);
  const peak = chart && watchChartPeak(sessionTexts, block, chart);
  const { dose, distance, pace } = block;
  const figures: Figure[] = [
    ...(dose === null
      ? []
      : [{ term: sessionTexts("Watch.Dose"), value: String(dose), hint: sessionTexts("Watch.Dose.Basis") }]),
    ...(distance ? [{ term: sessionTexts("Watch.Distance"), ...distance }] : []),
    ...(pace
      ? [{ term: sessionTexts(PACES[pace.unit].label), value: pace.value, unit: sessionTexts(PACES[pace.unit].unit) }]
      : []),
  ];
  return (
    <div className="effort-watch stack-sm">
      <h3 className="label">{sessionTexts("Watch.Block")}</h3>
      <p className="muted small num">{watchLine(sessionTexts, workout, view, block)}</p>
      {figures.length > 0 && <Figures items={figures} />}
      {(heartRate !== null || chart) && <h3 className="label">{sessionTexts("Watch.HeartRate")}</h3>}
      {heartRate !== null && <p className="muted small">{heartRate}</p>}
      {chart && (
        <HeartRateChart
          name={watchChartName(sessionTexts, view, block, chart)}
          bands={chart.bands}
          ticks={chart.ticks}
          times={chart.times.map(({ x, time }) => ({ x, time: watchChartClock(time) }))}
          lines={chart.lines}
          peak={peak ? { ...chart.peak, name: peak } : undefined}
        />
      )}
      {block.zones.length > 0 && (
        <>
          <h3 className="label" id={zonesTitle}>
            {sessionTexts("Watch.Zones")}
          </h3>
          <ZoneList
            labelledBy={zonesTitle}
            zones={block.zones.map(({ number, lower, upper, minutes, percent }) => ({
              zone: number as ZoneTime["zone"],
              range: `${lower}–${upper}`,
              time: sessionTexts("Watch.Minutes", String(minutes)),
              share: percent,
            }))}
          />
        </>
      )}
      {block.wrist && <Alert kind="warn">{sessionTexts("Watch.Wrist")}</Alert>}
    </div>
  );
}
