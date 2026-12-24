import { describe, expect, it } from "vitest";
import { muscleCardNames, muscleCardOf } from "../../src/rules/muscle-card";
import muscles from "../../src/texts/muscles.fr.json";
import { reader } from "../../src/texts/texts";

const texts = reader(muscles);
const text = (key: string) => texts(key as keyof typeof muscles);

describe("the muscle card of the site", () => {
  it("writes the names after the first one in lower case", () => {
    expect(muscleCardNames(["quads", "glutes", "lats"], text)).toBe("Quadriceps, fessiers, grand dorsal");
  });

  it("leaves out a level without muscles, and ends with those that did not work", () => {
    const card = muscleCardOf({ principal: ["abs"], secondary: [], support: ["traps"] }, "Volume", text, ["calves"]);

    expect(card.muscles).toEqual({ abs: 3, traps: 1 });
    expect(card.levels).toEqual([
      { intensity: 3, name: "Élevé", muscles: "Abdominaux" },
      { intensity: 1, name: "Faible", muscles: "Trapèzes" },
      { intensity: 0, name: "Aucun", muscles: "Mollets" },
    ]);
  });
});
