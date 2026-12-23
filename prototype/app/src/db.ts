import { CapacitorSQLite, SQLiteConnection, type SQLiteDBConnection } from "@capacitor-community/sqlite";

export type Session = { id: string; performed_on: string; kind: string; title: string; notes: string | null; rpe: number | null };

const VERSION = 1;
const SCHEMA = `create table if not exists sessions (
  id text primary key, performed_on text not null, kind text not null, title text not null, notes text,
  rpe integer check (rpe between 1 and 10)
) strict;`;

let db: SQLiteDBConnection;

export async function open() {
  db = await new SQLiteConnection(CapacitorSQLite).createConnection("chalker", false, "no-encryption", VERSION, false);
  await db.open();
  await db.execute(SCHEMA);
}

export const sessions = async (): Promise<Session[]> =>
  (await db.query("select * from sessions order by performed_on desc, rowid desc")).values ?? [];

const insert = (s: Session) => ({
  statement: "insert into sessions (id, performed_on, kind, title, notes, rpe) values (?, ?, ?, ?, ?, ?)",
  values: [s.id, s.performed_on, s.kind, s.title, s.notes, s.rpe],
});

export const add = (s: Omit<Session, "id">) => db.executeSet([insert({ id: crypto.randomUUID(), ...s })], true);

/** All or nothing: a backup that fails leaves what was there. */
export const replaceAll = (rows: Session[]) =>
  db.executeSet([{ statement: "delete from sessions", values: [] }, ...rows.map(insert)], true);

/** Made-up history, to judge scrolling on a list of a real size. */
export async function fill(count: number) {
  const kinds = [["Force", "Back squat 5 × 5"], ["AMRAP", "Cindy, 20 min"], ["For Time", "Fran"], ["EMOM", "Power clean, 10 min"], ["Renfo", "Tirage et gainage"]] as const;
  const rows = Array.from({ length: count }, (_, i): Session => {
    const [kind, title] = kinds[i % kinds.length]!;
    const day = new Date(); day.setDate(day.getDate() - 2 * i - 1);
    return { id: crypto.randomUUID(), performed_on: localDay(day), kind, title, notes: i % 3 ? null : "Séance inventée pour l’essai.", rpe: 5 + (i % 5) };
  });
  await db.executeSet(rows.map(insert), true);
}

export const localDay = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
