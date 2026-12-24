import { describe, expect, it } from "vitest";
import type { SkillAchievement } from "../../src/rules/skill-achievement";
import { skillCatalogueGet } from "../../src/rules/skill-catalogue";
import {
  removeModelFind,
  skillModelLoad,
  skillModelPost,
  skillModelSavedPosition,
  skillModelStatus,
} from "../../src/rules/skill-page";
import { newSkillProgress } from "../../src/rules/skill-progress";
import skillPages from "../../src/texts/skillPages.fr.json";
import { reader } from "../../src/texts/texts";
import { CREATED, newId, skillCatalogue } from "../comparison/made-up";

// The rules of Skill.cshtml.cs and Remove.cshtml.cs, which the C# runs on a database: no comparison.

const TODAY = "2026-12-12";
const NOW = "2026-12-12T19:00:00.000Z";
// Levels 1, 3, 5, 8, 10, 12, 15: the first of its skillset.
const ringRow = skillCatalogueGet(skillCatalogue, "ring-row");

const achievement = (level: number, key = "ring-row"): SkillAchievement => ({
  id: "kept",
  skillKey: key,
  level,
  achievedOn: "2026-11-01",
  note: "Avant",
  createdAt: CREATED,
  updatedAt: CREATED,
});

function post(
  position: number | null,
  saved: number | null = null,
  form: { date?: string | null; note?: string | null; confirmed?: boolean } = {},
  skill = ringRow,
) {
  const progress = newSkillProgress(skillCatalogue, saved === null ? {} : { [skill.key]: saved });
  const stored = saved === null ? null : achievement(saved, skill.key);
  const { date = TODAY, note = null, confirmed = false } = form;
  return skillModelPost(skill, progress, stored, { position, date, note, confirmed }, TODAY, NOW, newId);
}

describe("the slider of a skill", () => {
  const last = ringRow.levels.length;

  it("takes only its own positions", () => {
    for (const position of [null, -1, last + 1]) expect(post(position)).toStrictEqual({ outcome: "badPosition" });
    expect(post(last).outcome).toBe("save");
  });

  it("asks before removing a saved level, and does nothing without one", () => {
    expect(post(0, 3)).toStrictEqual({ outcome: "remove" });
    // The date is not looked at.
    expect(post(0, null, { date: null })).toStrictEqual({ outcome: "unchanged" });
  });

  it("refuses a wrong form", () => {
    expect(post(1, null, { date: "2026-12-13" })).toStrictEqual({ outcome: "errors", errors: ["dateInFuture"] });
    expect(post(1, null, { date: null })).toStrictEqual({ outcome: "errors", errors: ["dateRequired"] });
  });

  it("saves a first level", () => {
    expect(post(2, null, { note: " Propre " })).toStrictEqual({
      outcome: "save",
      raised: true,
      achievement: {
        id: expect.any(String),
        skillKey: "ring-row",
        level: 3,
        achievedOn: TODAY,
        note: "Propre",
        createdAt: NOW,
        updatedAt: NOW,
      },
    });
  });

  it("keeps the date and note of the saved level sent again with nothing else", () => {
    expect(post(2, 3)).toStrictEqual({ outcome: "unchanged" });
    expect(post(2, 3, { note: "Propre" })).toMatchObject({ outcome: "save", raised: false });
    expect(post(2, 3, { date: "2026-12-11" })).toMatchObject({ outcome: "save", raised: false });
  });

  it("replaces the saved achievement, up or down", () => {
    expect(post(3, 3)).toMatchObject({
      outcome: "save",
      raised: true,
      achievement: { id: "kept", level: 5, achievedOn: TODAY, note: null, createdAt: CREATED, updatedAt: NOW },
    });
    expect(post(1, 3)).toMatchObject({ outcome: "save", raised: false, achievement: { level: 1 } });
  });

  it("compares with the level capped at the goal", () => {
    expect(post(last, 1000)).toStrictEqual({ outcome: "unchanged" });
  });

  it("asks once more for a locked skill that has no level", () => {
    const locked = skillCatalogue.all.find((s) => s.requires.length > 0);
    if (!locked) throw new Error("No skill with a prerequisite");
    expect(post(1, null, { note: "a\r\nb" }, locked)).toStrictEqual({ outcome: "confirm", note: "a\nb" });
    expect(post(1, null, { confirmed: true }, locked).outcome).toBe("save");
    // A level already saved: not locked any more.
    expect(post(1, locked.levels[0], { note: "x" }, locked).outcome).toBe("save");
  });

  it("is at the highest level reached", () => {
    expect([null, 0, 1, 2, 3, 15, 16].map((level) => skillModelSavedPosition(ringRow, level))).toEqual([
      0,
      0,
      1,
      1,
      2,
      last,
      last,
    ]);
  });
});

describe("the page of a skill", () => {
  const load = (key: string, levels: Record<string, number> = {}) =>
    skillModelLoad(skillCatalogue, newSkillProgress(skillCatalogue, levels), key);
  const next = skillCatalogue.all.find((s) => s.requires.includes("ring-row"));
  if (!next) throw new Error("Nothing follows ring-row");

  it("does not know a key that is not in the tree", () => {
    expect(load("gone")).toBeNull();
  });

  it("shows what comes before and after, what is missing and what became available", () => {
    const before = load(next.key);
    expect(before?.requires.map((r) => r.skill.key)).toEqual(next.requires);
    expect(before?.missing).toStrictEqual(before?.requires);
    expect(before?.state).toBe("locked");

    const after = load("ring-row", { "ring-row": ringRow.levels.at(-1) as number });
    expect(after?.state).toBe("achieved");
    expect(after?.level).toBe(ringRow.levels.at(-1));
    expect(after?.unlocked.map((s) => s.key)).toContain(next.key);
    expect(after?.leadsTo.map((r) => r.skill.key)).toContain(next.key);
    expect(load(next.key, { "ring-row": 1000 })?.missing.map((r) => r.skill.key)).not.toContain("ring-row");
    // A started skill that follows is not one that became available.
    expect(load("ring-row", { "ring-row": 1000, [next.key]: 0 })?.unlocked.map((s) => s.key)).not.toContain(next.key);
  });

  it("says where a removal leads", () => {
    const find = (key: string, levels: Record<string, number>) =>
      removeModelFind(skillCatalogue, newSkillProgress(skillCatalogue, levels), skillCatalogueGet(skillCatalogue, key));
    const end = skillCatalogue.all.find((s) => !skillCatalogue.all.some((o) => o.requires.includes(s.key)));
    if (!end) throw new Error("No end of a branch");

    expect(find("ring-row", { "ring-row": 1000 })).toStrictEqual({ after: "available", hasFollowers: true });
    expect(find("ring-row", { "ring-row": 1 })).toStrictEqual({ after: "available", hasFollowers: false });
    expect(find(next.key, { [next.key]: 1 })).toStrictEqual({ after: "locked", hasFollowers: false });
    expect(find(end.key, { [end.key]: 1000 }).hasFollowers).toBe(false);
  });
});

describe("the line under the name of a skill", () => {
  const texts = reader<string>(skillPages);
  const skill = ringRow;
  const status = (state: "available" | "firstRep" | "achieved", level: number | null, date: string | null) =>
    skillModelStatus(skill, state, level, date, texts);

  it("is the state alone without a saved level", () => {
    expect(status("available", null, null)).toBe("Disponible");
  });

  it("says the best set of a started skill against its goal, and since when", () => {
    expect(status("firstRep", 1, "2 octobre 2026")).toBe("1re rep · 1/10 reps, depuis le 2 octobre 2026");
  });

  it("says since when an achieved skill is", () => {
    expect(status("achieved", 10, "2 octobre 2026")).toBe("Acquis, depuis le 2 octobre 2026");
  });
});
