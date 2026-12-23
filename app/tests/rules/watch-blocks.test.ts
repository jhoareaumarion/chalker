import { watchBlockOf, zoneStackOf } from "../../src/rules/watch-block";
import type { Workout } from "../../src/rules/workout";
import { workoutViewOf } from "../../src/rules/workout-view";
import { compare } from "../comparison/compare";

const capital = (text: string) => text.charAt(0).toUpperCase() + text.slice(1);

/** The words of the site are keys here: `Watch.Line.Source|Polar|...`. */
compare("watch-blocks", ({ workout, sensor, zone }: { workout: Workout; sensor: string | null; zone: string }) => {
  const block = watchBlockOf(workout, sensor);
  const view = workoutViewOf(workout, zone);
  const watch = workout.device === null ? "Polar" : `Polar ${workout.device}`;
  const times = `${view.start}|${view.end}|${view.minutes}`;
  const [average, maximum] = [block.averageHeartRate, block.maximumHeartRate];
  return {
    view: {
      day: view.day,
      time: view.start,
      end: view.end,
      minutes: view.minutes,
      distance: view.distance && `${view.distance} km`,
    },
    line: block.source
      ? `Watch.Line.Source|${watch}|Watch.Source.${block.source}|${times}`
      : `Watch.Line|${watch}|${times}`,
    dose: block.dose,
    distance: block.distance?.value ?? null,
    distanceUnit: block.distance?.unit ?? null,
    paceLabel: block.pace && (block.pace.unit === "kilometresPerHour" ? "Watch.Speed" : "Watch.Pace"),
    pace: block.pace?.value ?? null,
    paceUnit: block.pace && `Watch.Pace.${capital(block.pace.unit)}`,
    heartRate:
      average !== null && maximum !== null
        ? `Watch.HeartRate.Both|${average}|${maximum}`
        : average !== null
          ? `Watch.HeartRate.Average|${average}`
          : maximum !== null
            ? `Watch.HeartRate.Max|${maximum}`
            : null,
    zones: block.zones,
    wrist: block.wrist,
    stack: zoneStackOf(workout),
  };
});
