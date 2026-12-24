import type { Athlete } from "../rules/athlete";
import type { Movements } from "../rules/movement";
import type { RepMaxRecord } from "../rules/rep-max-record";
import type { SkillAchievement } from "../rules/skill-achievement";
import type { Database } from "../storage/database";
import { achievements, records } from "../storage/tables";

// What the rules of several pages take, read once until something changes. The catalogues are in catalogues.ts.

/**
 * A reading that several readers share: the first one that asks does it, the others wait for the same answer, until the
 * data changes. The answer is shared too: it is never changed in place.
 */
export function shared<T>(read: (data: Database) => Promise<T>): (data: Database) => Promise<T> {
  const held = new WeakMap<Database, { readonly changes: number; readonly answer: Promise<T> }>();
  return (data) => {
    const changes = data.changes.get();
    const former = held.get(data);
    if (former?.changes === changes) return former.answer;
    const answer = read(data);
    held.set(data, { changes, answer });
    answer.catch(() => {
      if (held.get(data)?.answer === answer) held.delete(data); // the next one tries again
    });
    return answer;
  };
}

/** The movements by id, those of the seed and those the athlete added. */
export const allMovements: (data: Database) => Promise<Movements> = shared((data) => data.movements());

/** The settings of the athlete, those of a new one until they choose. */
export const theAthlete: (data: Database) => Promise<Athlete> = shared((data) => data.athlete());

/** Every record, of every lift. */
export const allRecords: (data: Database) => Promise<readonly RepMaxRecord[]> = shared((data) => data.all(records));

/** The level reached on each skill that has one. */
export const allAchievements: (data: Database) => Promise<readonly SkillAchievement[]> = shared((data) =>
  data.all(achievements),
);
