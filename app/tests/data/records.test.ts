import { beforeEach, describe, expect, it, type MockInstance, vi } from "vitest";
import { catalogues } from "../../src/catalogues";
import {
  addAllOffers,
  addOffer,
  addRecord,
  correctRecord,
  declineOffer,
  deleteRecord,
  ignoreAttempts,
  readOffers,
} from "../../src/data/records";
import { automaticPrsMarked } from "../../src/rules/automatic-prs";
import { movementKeyOf } from "../../src/rules/movement";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { dismissals, records, sessions } from "../../src/storage/tables";
import { session, set, strength } from "../comparison/made-up";
import { nodeSqlite } from "../storage/node";

// What the pages of a record write, on a real database: one write each.

const TODAY = "2026-12-24";

let data: Database;
let squat: string;
let write: MockInstance<Database["write"]>;

beforeEach(async () => {
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, "2026-01-01T00:00:00.000Z");
  const key = movementKeyOf("Back squat");
  squat = [...(await data.movements()).values()].find((m) => m.nameKey === key)?.id ?? "";
  write = vi.spyOn(data, "write");
});

const writes = () => write.mock.calls.length;

const form = (load: string, more: { reps?: number | null; date?: string; note?: string } = {}) => ({
  reps: 1,
  load,
  date: TODAY,
  note: "",
  ...more,
});

/** A done session of back squats, at these loads for one rep. */
async function done(on: string, ...loads: number[]) {
  const sets = loads.map((load) => ({ ...set("Back squat", 1, load), movementId: squat }));
  const made = session(on, [strength(sets)]);
  await data.write(save(sessions, made));
  write.mockClear();
  return made;
}

const loads = async () => (await data.all(records)).map((r) => r.loadKg.toString()).sort();

describe("a record entered by hand", () => {
  it("is written once, with a comma or a point", async () => {
    await addRecord(data, squat, form("97,5", { note: " haut " }), TODAY);
    await addRecord(data, squat, form("98.25"), TODAY);

    expect(writes()).toBe(2);
    expect(await loads()).toEqual(["97.5", "98.25"]);
    const [first] = (await data.all(records)).filter((r) => r.note !== null);
    expect(first).toMatchObject({ note: "haut", sessionId: null, performedOn: TODAY });
    expect(first?.notifiedAt).not.toBeNull();
  });

  it("is refused with every error, and nothing is written", async () => {
    const refused = await addRecord(data, "none", form("", { reps: null, date: "2026-12-25" }), TODAY);

    expect(refused.errors).toEqual(["liftRequired", "repsRequired", "loadRequired", "dateInFuture"]);
    expect(writes()).toBe(0);
  });
});

describe("a record a session made", () => {
  it("stays linked to it when corrected, and marks no set at a load none has", async () => {
    const made = await done("2026-12-01", 100);
    await addOffer(data, made.parts[0]?.type === "strength" ? (made.parts[0].sets[0]?.id ?? "") : "");
    const [record] = await data.all(records);
    write.mockClear();

    await correctRecord(data, record?.id ?? "", form("105", { date: "2026-12-01" }), TODAY);

    expect(writes()).toBe(1);
    const after = await data.all(records);
    expect(after).toMatchObject([{ sessionId: made.id, createdAt: record?.createdAt }]);
    expect(automaticPrsMarked(made, after, new Set([squat]))).toEqual(new Set());
  });

  it("is offered again once deleted", async () => {
    await done("2026-12-01", 100);
    await addAllOffers(data);
    const [record] = await data.all(records);

    await deleteRecord(data, record?.id ?? "");

    expect(await data.all(records)).toEqual([]);
    expect(await readOffers(data)).toHaveLength(1);
  });

  it("is not there to correct once deleted", async () => {
    expect(await correctRecord(data, "gone", form("100"), TODAY)).toBeNull();
    expect(writes()).toBe(0);
  });
});

describe("« PR trouvés »", () => {
  it("adds them all in one write, the oldest session first", async () => {
    await done("2026-12-08", 110);
    await done("2026-12-01", 100);

    await addAllOffers(data);

    expect(writes()).toBe(1);
    expect(await loads()).toEqual(["100", "110"]);
    expect(await readOffers(data)).toEqual([]);
  });

  it("offers a declined set no more", async () => {
    await done("2026-12-01", 100);
    const [offer] = await readOffers(data);

    await declineOffer(data, offer?.set.id ?? "");

    expect(writes()).toBe(1);
    expect(await readOffers(data)).toEqual([]);
    expect(await data.all(records)).toEqual([]);
  });

  it("keeps the rest of the session whose set is declined", async () => {
    const made = await done("2026-12-01", 100);
    await data.write(save(sessions, { ...made, notes: "Dur", rpe: 8 }));
    const [offer] = await readOffers(data);

    await declineOffer(data, offer?.set.id ?? "");

    expect(await data.find(sessions, made.id)).toMatchObject({ notes: "Dur", rpe: 8 });
  });
});

describe("« Ignorer » a PR to attempt", () => {
  it("writes the estimate of each rep count to attempt, and nothing for another", async () => {
    await addRecord(data, squat, form("100", { date: "2026-12-01" }), TODAY);
    const sets = [{ ...set("Back squat", 5, 100), movementId: squat }];
    await data.write(save(sessions, session("2026-12-20", [strength(sets)])));
    write.mockClear();

    await ignoreAttempts(data, squat, 3, TODAY);
    expect(writes()).toBe(0);
    await ignoreAttempts(data, squat, null, TODAY);

    expect(writes()).toBe(1);
    expect((await data.all(dismissals)).map((d) => d.reps)).toEqual([1]);
    await ignoreAttempts(data, squat, null, TODAY);
    expect(writes()).toBe(1);
  });
});
