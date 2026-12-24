import type { Sqlite } from "../../src/storage/sqlite";

// In place of src/storage/android.ts under `npm run dev`: the database is in the development server (vite.config.ts).

async function ask(...asked: unknown[]) {
  const answer = await fetch("/dev-database", {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify(asked),
  });
  if (!answer.ok) throw new Error(await answer.text());
  return answer.json();
}

export const androidSqlite: Sqlite = {
  open: async (name) => ({
    path: await ask("open", name),
    query: (sql, values = []) => ask("query", name, sql, values),
    run: (statements) => ask("run", name, statements),
    runAlone: (statement) => ask("runAlone", name, statement),
    close: () => ask("close", name),
  }),
  remove: (name) => ask("remove", name),
};
