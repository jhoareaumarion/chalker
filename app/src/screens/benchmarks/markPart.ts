import { catalogues } from "../../catalogues";
import type { Benchmark, BenchmarkLevel } from "../../rules/benchmark-catalogue";
import { sessionMarkPart } from "../../rules/session-rules";
import { save } from "../../storage/database";
import { database } from "../../storage/storage";
import { sessions } from "../../storage/tables";

// MarkBenchmark.cshtml.cs, its posts. The session is read again, so that nothing written since is lost.

async function write(sessionId: string, position: number, benchmark: Benchmark | null, level: BenchmarkLevel) {
  const data = await database();
  const [session] = await data.all(sessions, "id = ?", sessionId);
  const changed = session && sessionMarkPart(session, position, benchmark, level, new Date().toISOString());
  if (changed) await data.write(save(sessions, changed));
}

export const markPart = (sessionId: string, position: number, key: string, level: BenchmarkLevel) => {
  const benchmark = catalogues.benchmarks.byKey.get(key);
  return benchmark ? write(sessionId, position, benchmark, level) : Promise.resolve();
};

export const unmarkPart = (sessionId: string, position: number) => write(sessionId, position, null, "rx");
