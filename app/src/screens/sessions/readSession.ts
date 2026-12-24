import { catalogues } from "../../catalogues";
import { theSessionMap } from "../../data/muscles";
import { allMovements, theAthlete } from "../../data/shared";
import { comparisonViewsOf } from "../../rules/comparison-view";
import { MOVEMENT_CATALOGUE_MUSCLES } from "../../rules/movement-catalogue-rules";
import { sessionMapOf } from "../../rules/session-map";
import type { Database } from "../../storage/database";
import { sessions } from "../../storage/tables";
import { idsIn, rowsOf } from "./readSessions";
import { partWords } from "./words";

/** All that the page of a session shows; null when there is none with this id. */
export async function readSession(data: Database, id: string) {
  const [row] = await rowsOf(data, "id = ?", id);
  if (!row) return null;
  const { session, parts } = row;
  const movements = await allMovements(data);
  const athlete = await theAthlete(data);
  const keys = parts.flatMap(({ benchmarkKey }) => benchmarkKey ?? []);
  const attempts =
    session.isPlanned || keys.length === 0
      ? []
      : await data.all(
          sessions,
          `id in (select session_id from session_parts where benchmark_key ${idsIn})`,
          JSON.stringify(keys),
        );
  return {
    row,
    movements,
    comparisons: comparisonViewsOf(session, attempts, athlete.sex, movements, partWords),
    muscles: session.isPlanned
      ? null
      : sessionMapOf(await theSessionMap(data), parts, session.performedOn, MOVEMENT_CATALOGUE_MUSCLES),
    /** What the athlete says their watch measures with. */
    sensors: { polar: athlete.polarSensor, garmin: athlete.garminSensor } as Readonly<Record<string, string | null>>,
    area: areaOf(session.areaKey),
  };
}

/** « Box · Zone Force », or the name of the area alone when its place has one. */
function areaOf(key: string | null): string | null {
  for (const place of catalogues.places.all) {
    const area = place.areas.find((a) => a.key === key);
    if (area) return place.areas.length > 1 ? `${place.name} · ${area.name}` : area.name;
  }
  return null;
}

export type SessionRead = NonNullable<Awaited<ReturnType<typeof readSession>>>;
