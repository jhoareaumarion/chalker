import { muscleFatigueEstimate, muscleFatigueOf } from "../../src/rules/muscle-fatigue";
import { musclePriorityLevels } from "../../src/rules/muscle-priority";
import type { ScoredSession } from "../../src/rules/muscle-volume";
import { compare } from "../comparison/compare";

interface Input {
  sessions: ScoredSession[];
  today: string;
  muscles: string[];
}

// Strict, without a tolerance: the power gives the same double as the C# for each of the seven ages that count.
compare("muscle-fatigue", ({ sessions, today, muscles }: Input) => {
  const fatigue = muscleFatigueEstimate(sessions, today);
  return {
    fatigue,
    levels: muscleFatigueOf(sessions, today, muscles),
    priority: musclePriorityLevels({}, fatigue, muscles),
  };
});
