import { describe, expect, it } from "vitest";
import type { SkillAchievement } from "../../src/rules/skill-achievement";
import { type Skill, skillCatalogueGet, skillFull } from "../../src/rules/skill-catalogue";
import { newSkillProgress } from "../../src/rules/skill-progress";
import { skillsModelPost, skillsModelSkillsets, skillsModelStatus } from "../../src/rules/start-skills";
import { CREATED, newId, skillCatalogue } from "../comparison/made-up";

// The rules of Start/Skills.cshtml.cs, which the C# runs on a database: no comparison of these (the cascade itself is
// compared in skill-declarations).

const TODAY = "2026-12-12";
const NOW = "2026-12-12T19:00:00.000Z";

const achievement = (skillKey: string, level: number): SkillAchievement => ({
  id: skillKey,
  skillKey,
  level,
  achievedOn: "2026-11-01",
  note: "Avant",
  createdAt: CREATED,
  updatedAt: CREATED,
});

const post = (key: string, achievements: SkillAchievement[]) =>
  skillsModelPost(skillCatalogue, achievements, key, TODAY, NOW, newId);

// A skill that needs one of another skillset.
const across = skillCatalogue.all.find((s) =>
  s.requires.some((k) => skillCatalogueGet(skillCatalogue, k).skillset !== s.skillset),
) as Skill;

describe("a tap on a skill", () => {
  it("does nothing on a key that is not in the tree", () => {
    expect(post("gone", [])).toBeNull();
  });

  it("marks the skill and what it misses at their goal, today", () => {
    const first = skillCatalogueGet(skillCatalogue, across.requires[0] as string);
    const result = post(across.key, [achievement(first.key, 0)]);

    expect(result?.done).toBe("marked");
    expect(result?.removed).toEqual([]);
    expect(result?.saved[0]).toStrictEqual({
      id: expect.any(String),
      skillKey: across.key,
      level: skillFull(across),
      achievedOn: TODAY,
      note: null,
      createdAt: NOW,
      updatedAt: NOW,
    });
    // A started one keeps its note and its id.
    expect(result?.saved.find((a) => a.skillKey === first.key)).toStrictEqual({
      ...achievement(first.key, skillFull(first)),
      achievedOn: TODAY,
      updatedAt: NOW,
    });
    expect(result?.with).toBe((result?.saved.length ?? 0) - 1);
    const other = result?.saved.slice(1).map((a) => skillCatalogueGet(skillCatalogue, a.skillKey).skillset) ?? [];
    expect(result?.elsewhere).toBe(other.filter((s) => s !== across.skillset).length);
    expect(result?.elsewhere).toBeGreaterThan(0);
  });

  it("counts those of another skillset than the tapped one", () => {
    // Pike push-up needs push-up and knee push-up, both of the pushing skillset.
    expect(post("pike-push-up", [])).toMatchObject({ with: 2, elsewhere: 2 });
  });

  it("removes an achieved skill with its achieved dependants, and leaves the others", () => {
    const first = across.requires[0] as string;
    const stored = [achievement(first, 1000), achievement(across.key, 1000), achievement("air-squat", 1)];
    const result = post(first, stored);

    expect(result).toMatchObject({ done: "removed", saved: [], with: 1 });
    expect(result?.removed).toEqual(stored.slice(0, 2));
  });

  it("counts each skillset", () => {
    const progress = newSkillProgress(skillCatalogue, { "ring-row": 1000, "push-up": 0 });
    const counts = skillsModelSkillsets(skillCatalogue, progress);

    expect(counts.map((c) => c.key)).toEqual(skillCatalogue.skillsets.map((s) => s.key));
    expect(counts.map((c) => c.total)).toEqual(skillCatalogue.skillsets.map((s) => s.skills.length));
    expect(counts.find((c) => c.key === "pulling")).toMatchObject({ achieved: 1, started: 0 });
    expect(counts.find((c) => c.key === "pushing")).toMatchObject({ achieved: 0, started: 1 });
  });
});

describe("the status line after a tap", () => {
  const skill = skillCatalogueGet(skillCatalogue, "ring-row");
  const name = skill.name;
  const marked = { key: "Start.Skills.Marked", slots: [name] };

  it.each([
    [0, 0, null],
    [1, 0, { key: "Start.Skills.MarkedWithOne", slots: [] }],
    [1, 1, { key: "Start.Skills.MarkedWithOneElsewhere", slots: [] }],
    [2, 0, { key: "Start.Skills.MarkedWith", slots: ["2"] }],
    [2, 1, { key: "Start.Skills.MarkedWithOneOfThemElsewhere", slots: ["2"] }],
    [3, 2, { key: "Start.Skills.MarkedWithElsewhere", slots: ["3", "2"] }],
  ])("marked with %i others, %i elsewhere", (count, elsewhere, detail) => {
    expect(skillsModelStatus(skill, "marked", count, elsewhere)).toStrictEqual({ title: marked, detail });
  });

  it.each([
    [0, { key: "Start.Skills.Removed", slots: [name] }],
    [1, { key: "Start.Skills.RemovedWithOne", slots: [name] }],
    [2, { key: "Start.Skills.RemovedWith", slots: [name, "2"] }],
  ])("removed with %i others", (count, title) => {
    expect(skillsModelStatus(skill, "removed", count, 0)).toStrictEqual({ title, detail: null });
  });
});
