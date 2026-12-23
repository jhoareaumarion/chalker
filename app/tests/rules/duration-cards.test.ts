import { durationCardMinutes, durationCardNamesWatch, durationCardOfferedMinutes } from "../../src/rules/duration-card";
import type { DurationSource } from "../../src/rules/session";
import { sessionLoadCounted } from "../../src/rules/session-load";
import { compare } from "../comparison/compare";

interface Input {
  sessionSeconds: number | null;
  source: DurationSource | null;
  watchSeconds: number | null;
}

compare("duration-cards", ({ sessionSeconds, source, watchSeconds }: Input) => {
  const card = { counted: sessionLoadCounted(sessionSeconds, source, watchSeconds), watchSeconds };
  return {
    minutes: durationCardMinutes(card),
    offeredMinutes: durationCardOfferedMinutes(card),
    namesWatch: durationCardNamesWatch(card),
  };
});
