import { expect, it } from "vitest";
import { readPlan } from "../../src/data/plan";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { bodyWeights, sessions, workouts } from "../../src/storage/tables";
import { weight } from "../storage/made-up";
import { newSqlite } from "../storage/node";
import { readLikeHome, workOutLikeHome } from "./like-home";
import { fillYears } from "./years";

// How long reading takes on several years. The screen of the tests on a phone writes the time of each one:
// docs/how-to/add-a-screen-to-the-app.md. The second time, the code is compiled and the file in memory.

const today = "2026-12-24";
/** On a computer they only show that the measures work. */
const years = import.meta.env.VITEST ? 2 : 5;
/** They measure and do not judge: a slow machine does not make them fail. */
const LIMIT = 120_000;

let data: Database;

it(
  `Speed: write ${years} years`,
  async () => {
    data = new Database(await openFile(await newSqlite()));
    await fillYears(data, { today, years });
  },
  LIMIT,
);

for (const time of ["first", "second"]) {
  it(
    `Speed: read every session whole, ${time} time`,
    async () => {
      expect((await data.all(sessions)).length > 0).toBe(true);
    },
    LIMIT,
  );
}

it(
  "Speed: read the sessions of 3 months whole",
  async () => {
    expect((await data.all(sessions, "performed_on > '2026-09-24'")).length > 0).toBe(true);
  },
  LIMIT,
);

it(
  "Speed: read every workout, with its heart rate",
  async () => {
    expect((await data.all(workouts)).length > 0).toBe(true);
  },
  LIMIT,
);

it(
  "Speed: read the id, the day and the types of every session",
  async () => {
    const kind = {
      read: (query: Parameters<typeof sessions.read>[0], where: string, values: Parameters<typeof sessions.read>[2]) =>
        query(
          `select id, performed_on, is_planned, (select json_group_array(type) from session_parts p
         where p.session_id = sessions.id) as types from sessions where ${where} order by performed_on`,
          values,
        ),
    };
    expect((await data.all(kind)).length > 0).toBe(true);
  },
  LIMIT,
);

let home: Awaited<ReturnType<typeof readLikeHome>>;

for (const time of ["first", "second"]) {
  it(
    `Speed: read as much as the home page, everything whole, ${time} time`,
    async () => {
      home = await readLikeHome(data);
    },
    LIMIT,
  );
  it(
    `Speed: work out as much as the home page, ${time} time`,
    async () => {
      expect(workOutLikeHome(home, today).attempts.length > 0).toBe(true);
    },
    LIMIT,
  );
}

for (const time of ["first", "second"]) {
  it(
    `Speed: read what a Renfo is proposed from, ${time} time`,
    async () => {
      const asked = { skills: ["strict-pull-up"], types: {}, lifts: [], area: "mvp-floor" };
      expect(await readPlan(data, asked, today)).not.toBeNull();
    },
    LIMIT,
  );
}

it(
  "Speed: save one weight",
  async () => {
    await data.write(save(bodyWeights, { ...weight, id: "speed", measuredOn: "2020-01-01" }));
  },
  LIMIT,
);
