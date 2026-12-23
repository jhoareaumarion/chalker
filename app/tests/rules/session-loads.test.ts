import type { DurationSource } from "../../src/rules/session";
import { sessionLoadCounted, sessionLoadMinutes, sessionLoadOf } from "../../src/rules/session-load";
import { compare } from "../comparison/compare";

interface Input {
  rating: number | null;
  sessionSeconds: number | null;
  source: DurationSource | null;
  watchSeconds: number | null;
}

compare("session-loads", ({ rating, sessionSeconds, source, watchSeconds }: Input) => {
  const counted = sessionLoadCounted(sessionSeconds, source, watchSeconds);
  return {
    minutes: sessionLoadMinutes(sessionSeconds),
    counted,
    load: sessionLoadOf(rating, counted?.seconds ?? null),
  };
});
