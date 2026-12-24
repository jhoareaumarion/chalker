import { catalogues } from "../../catalogues";
import { allMovements, shared, theAthlete } from "../../data/shared";
import { benchmarkGroupsOf, benchmarkHistoryOf, benchmarkHistoryRow, benchmarkVersionsOf } from "../../rules/benchmark-pages";
import { benchmarkComparisonBestOfEachVersion } from "../../rules/benchmark-comparison";
import { benchmarkAttemptOf } from "../../rules/comparison-view";
import type { Database } from "../../storage/database";
import { sessions } from "../../storage/tables";
import { rowsOf } from "../sessions/readSessions";
import { partWords } from "../sessions/words";
import { benchmarkTexts } from "./words";

const withAnAttempt = "id in (select session_id from session_parts where benchmark_key is not null)";

/** Every attempt of the athlete, oldest first. */
const allAttempts = shared(async (data) => benchmarkAttemptOf(await data.all(sessions, withAnAttempt)));

export async function readCatalogue(data: Database) {
  return benchmarkGroupsOf(
    catalogues.benchmarks,
    await allAttempts(data),
    await allMovements(data),
    partWords,
    benchmarkTexts,
  );
}

export async function readVersions(data: Database, key: string, asked: string | null) {
  const benchmark = catalogues.benchmarks.byKey.get(key);
  if (!benchmark) return null;
  return {
    benchmark,
    sex: (await theAthlete(data)).sex,
    ...benchmarkVersionsOf(
      benchmark,
      asked,
      await allAttempts(data),
      await allMovements(data),
      partWords,
      benchmarkTexts,
    ),
  };
}

export async function readHistory(data: Database, key: string) {
  const benchmark = catalogues.benchmarks.byKey.get(key);
  if (!benchmark) return null;
  const rows = await rowsOf(data, "id in (select session_id from session_parts where benchmark_key = ?)", key);
  const kept = new Set(benchmarkHistoryOf(rows.map(({ session }) => session), key).map(({ id }) => id));
  return {
    name: benchmark.name,
    movements: await allMovements(data),
    rows: rows.filter(({ session }) => kept.has(session.id)).map((row) => benchmarkHistoryRow(row, key)),
    best: benchmarkComparisonBestOfEachVersion(
      (await allAttempts(data)).filter((a) => a.part.benchmarkKey === key),
    ),
  };
}
