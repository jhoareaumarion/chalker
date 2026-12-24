import { catalogues } from "../../catalogues";
import { allMovements, shared, theAthlete } from "../../data/shared";
import { benchmarkComparisonBestOfEachVersion } from "../../rules/benchmark-comparison";
import {
  benchmarkGroupsOf,
  benchmarkHistoryOf,
  benchmarkHistoryRow,
  benchmarkVersionsOf,
} from "../../rules/benchmark-pages";
import { benchmarkAttemptOf } from "../../rules/comparison-view";
import type { Database } from "../../storage/database";
import { sessions } from "../../storage/tables";
import { rowsOf } from "../sessions/readSessions";
import { partWords } from "../sessions/words";
import { benchmarkTexts } from "./words";

// The sessions with an attempt only: a few of them, read on the index of the parts, never every session of the years.
const withAnAttempt = "id in (select session_id from session_parts where benchmark_key is not null)";

/** Every attempt of the athlete, for the latest of each benchmark in the list. */
const allAttempts = shared(async (data) => benchmarkAttemptOf(await data.all(sessions, withAnAttempt)));

const attemptsOf = async (data: Database, key: string) =>
  benchmarkAttemptOf(
    await data.all(sessions, "id in (select session_id from session_parts where benchmark_key = ?)", key),
  ).filter(({ part }) => part.benchmarkKey === key);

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
      await attemptsOf(data, key),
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
  const kept = new Set(
    benchmarkHistoryOf(
      rows.map(({ session }) => session),
      key,
    ).map(({ id }) => id),
  );
  return {
    name: benchmark.name,
    movements: await allMovements(data),
    rows: rows.filter(({ session }) => kept.has(session.id)).map((row) => benchmarkHistoryRow(row, key)),
    best: benchmarkComparisonBestOfEachVersion(
      benchmarkAttemptOf(rows.map(({ session }) => session)).filter(({ part }) => part.benchmarkKey === key),
    ),
  };
}
