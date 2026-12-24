import { allMovements, allRecords, theAthlete } from "../../data/shared";
import { savedRecordOf } from "../../rules/record-entry";
import { compareText } from "../../rules/strings";
import { weightBesideLoad } from "../../rules/weight-beside";
import type { Database } from "../../storage/database";
import { bodyWeights } from "../../storage/tables";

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

/** What a record just saved means; null once it is deleted. */
export async function readSaved(data: Database, liftId: string, recordId: string) {
  const records = (await allRecords(data)).filter((r) => r.movementId === liftId);
  const weights = weightBesideLoad(await data.all(bodyWeights), (await theAthlete(data)).showsWeightWithPrs);
  return savedRecordOf(recordId, records, weights);
}
