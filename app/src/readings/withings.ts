import {
  BODY_WEIGHT_WITHINGS,
  type BodyWeight,
  bodyWeightReceive,
  bodyWeightUpdate,
  type ReceivedWeighIn,
  receivedWeighInGroup,
} from "../rules/body-weight";
import { jsonNumber, jsonObject, jsonOf } from "../rules/json-values";
import { WITHINGS_MEASURES_REAL, WITHINGS_MEASURES_TYPES, withingsMeasuresRead } from "../rules/withings-measures";
import { type Change, type Read, save } from "../storage/database";
import { newId } from "../storage/ids";
import { bodyWeights } from "../storage/tables";
import { ReadingStopped, type Stopped } from "./brand";
import type { Counts, Reader } from "./reading";

/**
 * The weigh-ins of Withings: all of them the first time, then those added or corrected since. The cursor is the time of
 * the last answer, in its seconds; it moves once every page has come. A reading cut before begins again from it, and
 * what it reads twice changes nothing.
 */
export async function readWithings(reader: Reader): Promise<string | null> {
  let updatedAt: number | null = null;
  const seen = new Set<number>();
  for (let offset: number | null = null; ; ) {
    const { body } = await reader.ask("/measure", {
      meastypes: WITHINGS_MEASURES_TYPES,
      category: String(WITHINGS_MEASURES_REAL),
      ...(reader.cursor === null ? {} : { lastupdate: reader.cursor }),
      ...(offset === null ? {} : { offset: String(offset) }),
    });
    const answer = jsonObject(jsonOf(body));
    const stopped = stoppedBy(jsonNumber(answer?.status));
    if (stopped !== null) throw new ReadingStopped(stopped);
    const page = withingsMeasuresRead(answer?.body, reader.zone);
    if (page === null) throw new ReadingStopped("malformed");
    updatedAt ??= page.updatedAt; // of the first page: what changed while the others came is for the next reading
    const { weighIns, outOfRange } = receivedWeighInGroup(page.values);
    await reader.change((read, counts) => {
      counts.unread += page.unread + outOfRange;
      return received(weighIns, read, counts);
    });
    if (page.next === null) break;
    if (seen.has(page.next)) throw new ReadingStopped("malformed"); // it would turn round for ever
    seen.add(page.next);
    offset = page.next;
  }
  // One second less: « after this date » may leave out what came in the same one.
  return updatedAt === null ? reader.cursor : String(Math.max(0, updatedAt - 1));
}

/** How many values SQLite takes in one query. */
const SOME = 500;

async function received(weighIns: readonly ReceivedWeighIn[], read: Read, counts: Counts): Promise<readonly Change[]> {
  const now = new Date();
  const instant = ({ at }: ReceivedWeighIn) => new Date(at).toISOString();
  const known = new Map<string | null, BodyWeight>();
  for (let from = 0; from < weighIns.length; from += SOME) {
    const some = weighIns.slice(from, from + SOME).map(instant);
    const where = `source = ? and source_at in (${some.map(() => "?").join()})`;
    for (const weight of await read(bodyWeights, where, BODY_WEIGHT_WITHINGS, ...some))
      known.set(weight.sourceAt, weight);
  }
  return weighIns.flatMap((weighIn) => {
    const former = known.get(instant(weighIn));
    if (former === undefined) {
      counts.weighIns++;
      return [save(bodyWeights, bodyWeightReceive(weighIn, now, newId))];
    }
    // Null for one that the athlete deleted: it does not come back.
    const corrected = bodyWeightUpdate(former, weighIn, now);
    if (corrected === null) return [];
    counts.corrected++;
    return [save(bodyWeights, corrected)];
  });
}

/**
 * Withings answers 200 to everything, and says in the body how it went. Its two documents disagree on some numbers (100
 * is « no data » in one, a failed sign-in in the other; 214 an error or an access not given): those are `unavailable`,
 * since the other reasons ask something of the athlete.
 */
function stoppedBy(status: number | null): Stopped | null {
  if (status === 0) return null;
  if (status === null) return "malformed";
  if (status === 401 || status === 342 || status === 343) return "refused";
  if (UNAUTHORIZED.includes(status)) return "partial";
  return status === 601 ? "tooMany" : "unavailable";
}

/** The person did not give this access. */
const UNAUTHORIZED: readonly number[] = [277, 2553, 2555];
