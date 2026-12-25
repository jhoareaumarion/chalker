import type { BrandAnswer } from "../../src/readings/brand";
import { type Reading, type ReadingContext, readBrand } from "../../src/readings/reading";
import { newAthlete } from "../../src/rules/athlete";
import type { ReadBrand } from "../../src/rules/reading-limit";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes } from "../../src/storage/tables";
import { newSqlite } from "../storage/node";

// Brands that answer what a test makes up, in the form of their public documentation. No request leaves.

/** A logbook that was just begun. */
export async function newData() {
  const database = new Database(await openFile(await newSqlite()));
  await database.write(save(athletes, newAthlete()));
  return database;
}

export const ok = (body: unknown): BrandAnswer => ({ status: 200, body: JSON.stringify(body) });
export const status = (status: number, body = ""): BrandAnswer => ({ status, body });

type Answer = BrandAnswer | Error;

/** Answers by path; a list gives its answers one after the other, then its last one again. */
export function newBrand(answers: Readonly<Record<string, Answer | readonly Answer[]>>) {
  const asked: { readonly path: string; readonly fields: Readonly<Record<string, string>> }[] = [];
  return {
    asked,
    /** The addresses asked, in order. */
    get paths() {
      return asked.map(({ path }) => path);
    },
    async ask(_: ReadBrand, path: string, fields: Readonly<Record<string, string>> = {}): Promise<BrandAnswer> {
      const given = [answers[path] ?? new Error(`Nothing answers ${path}`)].flat();
      const time = asked.filter((former) => former.path === path).length;
      asked.push({ path, fields });
      const answer = given[Math.min(time, given.length - 1)];
      if (answer === undefined || answer instanceof Error) throw answer;
      return answer;
    },
  };
}

export const read = (
  brand: ReadBrand,
  database: Database,
  { ask }: Pick<ReadingContext, "ask">,
  more: Partial<ReadingContext> = {},
): Promise<Reading> => readBrand(brand, { database, ask, zone: "Europe/Paris", ...more });
