import { expect, type Page, test } from "@playwright/test";
import { NAME } from "../src/storage/open";
import { type Sqlite, statement } from "../src/storage/sqlite";
import { nodeSqlite } from "../tests/storage/node";
import { android } from "./android";

const versionOf = async (sqlite: Sqlite) => {
  const file = await sqlite.open(NAME);
  const [row] = await file.query("pragma user_version");
  await file.close();
  return row?.user_version;
};

const setVersion = async (sqlite: Sqlite, sql: string) => {
  const file = await sqlite.open(NAME);
  await file.run([statement(sql)]);
  await file.close();
};

const problem = async (page: Page, words: string) => {
  await expect(page.getByRole("alert")).toContainText(words);
  await expect(page.getByRole("alert")).toContainText("ton carnet est sur ce téléphone");
  await expect(page.getByRole("navigation")).toHaveCount(0);
};

test("the database is made at the first opening, with the movements of the seed, and kept", async ({ page }) => {
  const sqlite = nodeSqlite();
  await android(page, undefined, sqlite);
  const read = async () => {
    const file = await sqlite.open(NAME);
    const rows = await file.query("select * from movements order by id").catch(() => []); // not made yet
    await file.close();
    return rows;
  };
  await page.goto("/");
  await expect.poll(async () => (await read()).length).toBeGreaterThan(100);
  const first = await read();
  await page.reload();
  // Still nothing of the athlete's: the first arrival, not Accueil.
  await expect(page.getByRole("heading", { level: 1, name: "Première arrivée dans Chalker" })).toBeAttached();
  await expect(page.getByRole("alert")).toHaveCount(0);
  expect(await read()).toEqual(first);
});

test("a database of a later version is refused, and says to update", async ({ page }) => {
  const sqlite = nodeSqlite();
  await setVersion(sqlite, "pragma user_version = 999");
  await android(page, undefined, sqlite);
  await page.goto("/");
  await problem(page, "Mets Chalker à jour");
  expect(await versionOf(sqlite)).toBe(999);
});

test("a migration that fails says so", async ({ page }) => {
  const sqlite = nodeSqlite();
  await setVersion(sqlite, "create table sessions (id text)"); // in the way of the first version
  await android(page, undefined, sqlite);
  await page.goto("/");
  await problem(page, "Il est resté comme avant");
  expect(await versionOf(sqlite)).toBe(0);
});

test("a database that opens but cannot be read says so", async ({ page }) => {
  const sqlite = nodeSqlite();
  await android(page, undefined, {
    ...sqlite,
    async open(name) {
      const file = await sqlite.open(name);
      const query: typeof file.query = async (sql, values) => {
        if (/from athletes/.test(sql)) throw new Error("disk I/O error");
        return file.query(sql, values);
      };
      return { ...file, query };
    },
  });
  await page.goto("/");
  await problem(page, "Ton carnet n’a pas pu être ouvert");
});

test("an opening that does not end is said, and the app comes when it does", async ({ page }) => {
  const sqlite = nodeSqlite();
  let end = () => {};
  const held = new Promise<void>((resolve) => {
    end = resolve;
  });
  await android(page, undefined, { ...sqlite, open: (name) => held.then(() => sqlite.open(name)) });
  await page.goto("/");
  await expect(page.getByRole("status")).toContainText("Ton carnet s’ouvre");
  await expect(page.getByRole("status")).toContainText("ferme Chalker");
  end();
  await expect(page.getByRole("heading", { level: 1, name: "Première arrivée dans Chalker" })).toBeAttached();
  await expect(page.getByRole("status")).toHaveCount(0);
});
