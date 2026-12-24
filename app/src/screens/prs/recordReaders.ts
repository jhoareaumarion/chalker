import { allMovements, allRecords } from "../../data/shared";
import { compareText } from "../../rules/strings";
import type { Database } from "../../storage/database";

/** The lifts of the catalogue, by name. */
export async function readLiftChoices(data: Database) {
  return [...(await allMovements(data)).values()]
    .filter((m) => m.isLift)
    .sort((a, b) => compareText(a.nameKey, b.nameKey))
    .map(({ id, name }) => ({ id, name }));
}

/** A record with the name of its lift; null when there is no such record. */
export async function readRecord(data: Database, id: string) {
  const record = (await allRecords(data)).find((r) => r.id === id);
  if (!record) return null;
  return { record, lift: (await allMovements(data)).get(record.movementId)?.name ?? "" };
}
