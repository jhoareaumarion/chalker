import type { ComponentProps } from "react";
import { addDays } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { formeOf } from "../../src/rules/forme";
import { homeToDoOf } from "../../src/rules/home-to-do";
import type { HomeForme } from "../../src/screens/home/HomeForme";
import type { HomeProgressionProps } from "../../src/screens/home/HomeProgression";
import type { HomeToDoProps } from "../../src/screens/home/HomeToDo";
import { partTexts, skillsetName } from "../../src/texts/texts";
import {
  accessory,
  amrap,
  benchmarkCatalogue,
  line,
  movementCatalogue,
  movements,
  session,
  set,
  skillCatalogue,
  strength,
} from "../comparison/made-up";
import { nights } from "../rules/watch-data";

// Made-up values for the three sections of the home page.

export const TODAY = "2026-12-24";

const words = {
  text: partTexts,
  skillsetName,
  warmupEnabled: true,
  skills: skillCatalogue,
  benchmarks: benchmarkCatalogue,
  movements: movementCatalogue,
};

const squat = strength([set("Back squat", 5, "90")]);
const renfo = accessory([line("Pull-up", [10]), line("Push-up", [15]), line("Air squat", [20])], { times: 3 });

export const toDo: HomeToDoProps = {
  today: TODAY,
  words,
  movements,
  offers: 3,
  toDo: homeToDoOf(
    [
      session(TODAY, [renfo, squat], { isPlanned: true }),
      session(addDays(TODAY, -1), [amrap(840, [line("Pull-up", [10])], { rounds: 9, extraReps: 12 })]),
      session(addDays(TODAY, -4), [squat], { isPlanned: true }),
    ],
    TODAY,
  ),
};

const sessions = Array.from({ length: 40 }, (_, i) =>
  session(addDays(TODAY, -(i * 2 + 1)), [], {
    rpe: 6 + (i % 3),
    durationSeconds: 3600 + (i % 4) * 300,
    durationSource: "typed",
  }),
);
const watched = nights(0, 40).map((night, i) => ({
  ...night,
  wakeDate: addDays(TODAY, -i),
  durationSeconds: 25200 + (i % 5) * 1500,
  meanRmssd: 55 + (i % 7),
}));

export const forme: ComponentProps<typeof HomeForme>["forme"] = formeOf(
  sessions,
  [],
  watched,
  TODAY,
  3,
  true,
) as ComponentProps<typeof HomeForme>["forme"];

export const progression: HomeProgressionProps = {
  force: {
    strength: {
      kind: "attempt",
      liftId: "lift",
      best: { reps: 1, prKg: Decimal.of("105"), estimateKg: Decimal.of("110"), source: { on: TODAY } as never },
      others: 2,
      retests: 1,
    },
    lift: "Back squat",
    planned: null,
  },
  skills: {
    achieved: 18,
    total: skillCatalogue.all.length,
    next: skillCatalogue.all.find((s) => s.key.length > 0 && s.levels.length > 3) ?? null,
    best: 3,
  },
  muscles: {
    hasSessions: true,
    historyDays: 9,
    provisional: true,
    priority: { principal: ["hamstrings", "calves", "pecs"], secondary: [], support: ["glutes"] },
    toStrengthen: ["hamstrings", "calves", "pecs"],
  },
};
