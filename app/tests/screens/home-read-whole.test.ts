import { expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { automaticPrsOffersOf } from "../../src/rules/automatic-prs";
import { addDays, type Day } from "../../src/rules/days";
import { formeOf } from "../../src/rules/forme";
import { homeStrengthOf } from "../../src/rules/home-strength";
import { homeToDoOf } from "../../src/rules/home-to-do";
import { prAttemptsReaderLoad } from "../../src/rules/pr-attempts-reader";
import { retestCandidatesLoad } from "../../src/rules/retest-candidates";
import { readHome } from "../../src/screens/home/readHome";
import { Database, remove } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { dismissals, nights, records, sessions, workouts } from "../../src/storage/tables";
import { fillYears } from "../data/years";
import { nodeSqlite } from "../storage/node";

// Accueil reads each rule its period: it must say what the whole history says.

const END = "2026-12-24";

/** The same, from everything the database holds. */
async function whole(data: Database, today: Day) {
  const all = await data.all(sessions);
  const past = all.filter((s) => !s.isPlanned && s.performedOn <= today);
  const plans = all.filter((s) => s.isPlanned);
  const athlete = await data.athlete();
  const kept = await data.all(records);
  const listed = [...(await data.movements()).values()];
  const lifts = new Set(listed.filter((m) => m.isLift).map((m) => m.id));
  const offers = all.flatMap((s) => automaticPrsOffersOf(s, kept, lifts)).length;
  const attempts = prAttemptsReaderLoad(
    { sessions: past, records: kept, movements: listed, dismissals: await data.all(dismissals) },
    catalogues.movements,
    today,
  );
  return {
    toDo: homeToDoOf([...plans, ...past], today),
    offers,
    forme: formeOf(past, await data.all(workouts), await data.all(nights), today, athlete.weeklyTarget, true),
    strength: homeStrengthOf(
      kept,
      attempts,
      retestCandidatesLoad(past, kept, listed, catalogues.movements, today),
      plans.some((s) => s.performedOn === today),
      offers,
      today,
    ),
  };
}

it("says what the whole history says, on several days, with and without the latest records", async () => {
  const data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, `${END}T08:00:00.000Z`);
  await fillYears(data, { today: END });

  const same = async (today: Day) => {
    const [light, full] = [await readHome(data, today), await whole(data, today)];
    expect({ ...light, strength: light.force?.strength ?? null }).toMatchObject(full);
    return full.strength?.kind;
  };
  const kinds = new Set<string | undefined>();
  for (const ago of [0, 1, 3, 90, 400]) kinds.add(await same(addDays(END, -ago)));
  // Without the records of the last year, lifts wait for a retest and old sets are offered.
  const late = (await data.all(records)).filter((r) => r.performedOn > addDays(END, -400));
  await data.write(...late.map((r) => remove(records, r.id)));
  for (const ago of [0, 100]) kinds.add(await same(addDays(END, -ago)));

  expect(kinds.size).toBeGreaterThan(0);
}, 120000);
