import { expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { theLiftingSessions, theLiftTrainings } from "../../src/data/lifting";
import { automaticPrsOffersOf } from "../../src/rules/automatic-prs";
import { addDays } from "../../src/rules/days";
import type { PrRetestsTraining } from "../../src/rules/pr-retests";
import { retestCandidatesLoad, retestCandidatesOf, retestCandidatesTrainings } from "../../src/rules/retest-candidates";
import type { Session } from "../../src/rules/session";
import { Database, remove, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { movements, records, sessions } from "../../src/storage/tables";
import { accessory, line, movement, quantity, record, session, set, strength } from "../comparison/made-up";
import { nodeSqlite } from "../storage/node";
import { fillYears } from "./years";

// The lifting of every year, read light, gives the rules what whole sessions give them.

const TODAY = "2026-12-24";

async function compareWithWhole(data: Database) {
  const whole = await data.all(sessions, "is_planned = 0");
  const light = await theLiftingSessions(data);
  const all = [...(await data.movements()).values()];
  const lifts = new Set(all.filter((m) => m.isLift).map((m) => m.id));
  const kept = await data.all(records);
  const offers = (from: readonly Session[]) =>
    from.flatMap((s) =>
      automaticPrsOffersOf(s, kept, lifts).map(({ set: offered, prAtDate }) => ({
        session: s.id,
        ...offered,
        prAtDate,
      })),
    );
  const sorted = (trainings: readonly PrRetestsTraining[]) => trainings.map((t) => Object.values(t).join()).sort();

  expect(offers(light)).toEqual(offers(whole));
  expect(sorted(await theLiftTrainings(data))).toEqual(sorted(retestCandidatesTrainings(whole, "9999-12-31")));
  const retests = retestCandidatesLoad(whole, kept, all, catalogues.movements, TODAY);
  expect(retestCandidatesLoad(light, kept, all, catalogues.movements, TODAY)).toEqual(retests);
  expect(
    retestCandidatesOf(
      (await theLiftTrainings(data)).filter((t) => t.on <= TODAY),
      kept,
      all,
      catalogues.movements,
      TODAY,
    ),
  ).toEqual(retests);
  return { offers: offers(whole), retests };
}

const empty = async () => new Database(await openFile(nodeSqlite()));

it("keeps what is easy to lose", async () => {
  const data = await empty();
  const [squat, deadlift, pullUp] = [movement("Back squat"), movement("Deadlift"), movement("Pull-up")];
  const perSide = movement("DB Row");
  const day = (ago: number) => addDays(TODAY, -ago);
  const kg = (value: number, pair = false) => [quantity("kg", value, pair)];
  const force = strength([
    set("Back squat", 5, 200, { isWarmup: true }),
    set("Back squat", 5, 110),
    set("Back squat", 5, 120),
    set("Back squat", 5, 120),
    set("Back squat", 3, 190, { failed: true }),
    set("Back squat", 1, 140, { prDeclined: true }),
    set("Back squat", 4, 180),
  ]);
  const renfo = accessory(
    [
      line("Back squat", [3, 3, 3], kg(130)),
      line("Deadlift", [5], kg(90, true)),
      line("Deadlift", [1], kg(160), { isWarmup: true }),
      line("DB Row", [5], kg(30)),
      line("Pull-up", [5], kg(20)),
    ],
    { times: 4 },
  );
  await data.write(
    ...[squat, deadlift, pullUp, perSide].map((m) => save(movements, m)),
    // Two sessions of one day, with the same load.
    save(sessions, session(day(2), [force, renfo])),
    save(sessions, session(day(2), [strength([set("Back squat", 5, 120)])], { performedAt: "07:00:00" })),
    save(sessions, session(day(200), [strength([set("Deadlift", 1, 100)])])),
    save(sessions, session(day(150), [], { plannedLifts: [deadlift.id, squat.id] })),
    save(sessions, session(day(100), [accessory([line("Pull-up", [10])])])),
    save(sessions, session(day(1), [strength([set("Back squat", 5, 300)])], { isPlanned: true })),
    save(sessions, session(addDays(TODAY, 1), [strength([set("Deadlift", 3, 150)])])),
    save(records, record("Back squat", 5, 100, day(400))),
    save(records, record("Deadlift", 1, 150, day(400))),
  );

  const found = await compareWithWhole(data);

  expect(found.offers.length).toBeGreaterThan(3);
});

it.each([true, false])(
  "gives over made-up years what whole sessions give (records thinned: %s)",
  async (thinned) => {
    const data = await empty();
    await data.addSeed(catalogues.movements, catalogues.aliases, `${TODAY}T08:00:00.000Z`);
    await fillYears(data, { today: TODAY });
    if (thinned) {
      const half = (await data.all(records)).filter((_, at) => at % 2 === 0);
      await data.write(...half.map((r) => remove(records, r.id)));
    }

    const found = await compareWithWhole(data);

    expect(found.offers.length).toBeGreaterThan(thinned ? 5 : 0);
    expect((await theLiftingSessions(data)).length).toBeGreaterThan(100);
  },
  60000,
);
