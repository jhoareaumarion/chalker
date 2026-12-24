import { catalogues } from "../catalogues";
import { athleteChooseSex } from "../rules/athlete";
import type { Day } from "../rules/days";
import { movementKeyOf } from "../rules/movement";
import { repMaxInputValidate, repMaxRecordCreate } from "../rules/rep-max-record-rules";
import type { Sex } from "../rules/sex";
import type { SkillAchievement } from "../rules/skill-achievement";
import { skillFull } from "../rules/skill-catalogue";
import { skillsModelPost } from "../rules/start-skills";
import { type Database, save } from "../storage/database";
import { newId } from "../storage/ids";
import { achievements, athletes, records } from "../storage/tables";
import { allAchievements, allMovements } from "./shared";

// The starting level of the first arrival (Start/Skills and Start/Maxes of the site): the rules are those of the site.

/** The nine landmarks offered in place of the seven trees (arrivee.html), by key. */
export const START_SKILLS = [
  "strict-pull-up",
  "toes-to-bar",
  "double-under",
  "pistol-squat",
  "rope-climb",
  "kipping-handstand-push-up",
  "handstand-walk",
  "bar-muscle-up",
  "ring-muscle-up",
] as const;

/** The lifts whose 1RM is asked, by their names in the catalogue (Start/Maxes.cshtml.cs). */
export const START_LIFTS = ["Back squat", "Front squat", "Deadlift", "Strict press", "Clean", "Snatch"] as const;

/**
 * What ticking these skills marks: each with what leads to it, at its goal, as a tap of the site's first arrival. One
 * that is marked already stays as it is, where a second tap would remove it.
 */
export function declaredSkills(
  keys: readonly string[],
  already: readonly SkillAchievement[],
  today: Day,
  now: string,
): readonly SkillAchievement[] {
  const marked: SkillAchievement[] = [];
  for (const key of keys) {
    const held = [...already, ...marked];
    const declared = catalogues.skills.byKey.get(key);
    if (!declared || held.some((a) => a.skillKey === key && a.level === skillFull(declared))) continue;
    for (const saved of skillsModelPost(catalogues.skills, held, key, today, now, newId)?.saved ?? []) {
      marked.push(saved);
    }
  }
  return marked;
}

const max = (load: string, today: Day) => repMaxInputValidate(1, load, today, "", today);

/** What is wrong with a load typed for a 1RM; null when it can be saved, or when nothing is typed. */
export const maxError = (load: string, today: Day) => (load.trim() ? (max(load, today).errors[0] ?? null) : null);

export interface StartingLevel {
  readonly sex: Sex;
  readonly skills: readonly string[];
  /** The loads as typed, by the name of the lift; an empty one says nothing. */
  readonly maxes: Readonly<Record<string, string>>;
}

/** What was written. */
export interface Begun {
  readonly skills: number;
  readonly maxes: number;
}

/**
 * Begins the logbook with what was given, in one write: all of it, or nothing. From then on the phone holds a logbook.
 */
export async function beginLogbook(data: Database, level: StartingLevel, today: Day, now: string): Promise<Begun> {
  const lifts = [...(await allMovements(data)).values()].filter((m) => m.isLift);
  const marked = declaredSkills(level.skills, await allAchievements(data), today, now);
  const maxes = START_LIFTS.flatMap((name) => {
    const { value } = max(level.maxes[name] ?? "", today);
    const lift = lifts.find((m) => m.nameKey === movementKeyOf(name));
    return value && lift ? [repMaxRecordCreate(lift.id, value, now, null, false, newId)] : [];
  });
  await data.write(
    save(athletes, athleteChooseSex(await data.athlete(), level.sex)),
    ...marked.map((achievement) => save(achievements, achievement)),
    ...maxes.map((record) => save(records, record)),
  );
  return { skills: marked.length, maxes: maxes.length };
}
