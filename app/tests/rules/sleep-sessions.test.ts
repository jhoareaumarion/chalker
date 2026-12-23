import {
  nightDrawingDraw,
  nightDrawingRead,
  nightDrawingWakeDate,
  type ReceivedSleep,
} from "../../src/rules/night-drawing";
import { compare } from "../comparison/compare";

compare("sleep-sessions", ({ sleeps, zone }: { sleeps: ReceivedSleep[]; zone: string }) => {
  const sessions = sleeps.map(nightDrawingRead).filter((session) => session !== null);
  const [first] = sessions;
  return first ? nightDrawingDraw("polar", nightDrawingWakeDate(first, zone), sessions, () => "new") : null;
});
