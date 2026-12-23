import { musclePriorityLevels, musclePriorityOf } from "../../src/rules/muscle-priority";
import { type MuscleScores, muscleScoreOf } from "../../src/rules/session-muscles";
import { compare } from "../comparison/compare";

interface Input {
  volume: MuscleScores;
  fatigue: MuscleScores;
  muscles: string[];
}

compare("muscle-priority", ({ volume, fatigue, muscles }: Input) => ({
  quads: musclePriorityOf(muscleScoreOf(volume, "quads"), muscleScoreOf(fatigue, "quads")),
  levels: musclePriorityLevels(volume, fatigue, muscles),
}));
