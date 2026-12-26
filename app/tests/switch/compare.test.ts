import { expect, it } from "vitest";
import { runDraft } from "../../src/data/sessionDrafts";
import { athleteChooseSex } from "../../src/rules/athlete";
import { Decimal } from "../../src/rules/decimal";
import { workoutUnlink } from "../../src/rules/workout";
import { type Change, type Database, remove, save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { statement } from "../../src/storage/sqlite";
import {
  achievements,
  athletes,
  bodyWeights,
  dismissals,
  movements,
  records,
  sessionDrafts,
  sessionFeelings,
  sessions,
  workouts,
} from "../../src/storage/tables";
import type { NewHere } from "../../src/switch/compare";
import { exported, type Loose } from "../site-copy/made-up-site";
import { record, weight } from "../storage/made-up";
import { compared, pause, phoneAlone, phoneWithCopy, sessionThere, site, uuid } from "./sides";

// Which logbook goes on, when both may have something new (screen 4 of passer-a-l-appli-ecrans.html).

const NOTHING: NewHere = { sessions: 0, records: 0, others: 0, drafts: 0, deleted: 0, run: false };
const now = () => new Date().toISOString();
const LATER = new Date(Date.now() + 3_600_000).toISOString();
const later = () => LATER;

const one = async <T>(all: Promise<readonly T[]>): Promise<T> => {
  const [first] = await all;
  if (!first) throw new Error("There is none");
  return first;
};
const done = (phone: Database) => one(phone.all(sessions, "is_planned = 0"));
const newSession = async (phone: Database, id = newId(), at = now()) => {
  const like = (await phone.all(sessions, "is_planned = 0"))[0];
  const values = like ?? { ...exported().sessions[0], plannedLifts: [], rpe: null };
  return { ...values, id, parts: [], plannedSets: [], createdAt: at, updatedAt: at };
};

it("the logbook of the site comes when nothing is new here", async () => {
  const both = await phoneWithCopy();
  const same = await compared(both);
  expect(same).toMatchObject({ keeps: "site", here: NOTHING, deletedThere: 0 });
  expect(same.there).toMatchObject({ sessions: [], records: [], others: 0, rows: [] });

  const more = await compared(
    both,
    site((document) => sessionThere(document, uuid(1), later())),
  );
  expect(more).toMatchObject({ keeps: "site", here: NOTHING });
  expect(more.there.sessions.map(({ id }) => id)).toEqual([uuid(1)]);
});

/** What the athlete does here, and what it counts as. */
const does: Readonly<Record<string, (phone: Database) => Promise<readonly [readonly Change[], Partial<NewHere>]>>> = {
  "a session": async (phone) => [[save(sessions, await newSession(phone))], { sessions: 1 }],
  "a session and its PR, once": async (phone) => {
    const session = await newSession(phone);
    const { movementId } = await one(phone.all(records));
    const pr = { ...record, id: newId(), movementId, sessionId: session.id, createdAt: now(), updatedAt: now() };
    return [[save(sessions, session), save(records, pr)], { sessions: 1 }];
  },
  "a session corrected": async (phone) => [
    [save(sessions, { ...(await done(phone)), notes: "Corrigée", updatedAt: now() })],
    { sessions: 1 },
  ],
  "a record": async (phone) => {
    const { movementId } = await one(phone.all(records));
    const pr = { ...record, id: newId(), movementId, sessionId: null, createdAt: now(), updatedAt: now() };
    return [[save(records, pr)], { records: 1 }];
  },
  "a skill": async (phone) => [
    [save(achievements, { ...(await one(phone.all(achievements))), note: "Enfin", updatedAt: now() })],
    { others: 1 },
  ],
  "a weight": async () => [
    [save(bodyWeights, { ...weight, id: newId(), measuredOn: "2026-12-01", createdAt: now(), updatedAt: now() })],
    { others: 1 },
  ],
  "a movement": async (phone) => {
    const like = await one(phone.all(movements, "created_by_athlete_id is not null"));
    return [[save(movements, { ...like, id: newId(), name: "Tirage", nameKey: "tirage" })], { others: 1 }];
  },
  "a setting": async (phone) => [[save(athletes, athleteChooseSex(await phone.athlete(), "men"))], { others: 1 }],
  "PRs put aside in one press": async (phone) => {
    const like = await one(phone.all(dismissals));
    const at = now();
    const aside = [3, 5].map((reps) =>
      save(dismissals, { ...like, id: newId(), reps, estimateKg: Decimal.of("90"), createdAt: at }),
    );
    return [aside, { others: 1 }];
  },
  "a rating": async (phone) => [
    [save(sessionFeelings, { id: (await done(phone)).id, fatigue: 0, soreness: null, ratedAt: now() })],
    { others: 1 },
  ],
  "a workout that is no longer linked": async (phone) => {
    const linked = workoutUnlink(await one(phone.all(workouts, "session_id is not null")));
    if (!linked) throw new Error("It has no session");
    return [[save(workouts, linked)], { others: 1 }];
  },
  "a session half typed": async () => [[save(sessionDrafts, { id: "new", content: "{}" })], { drafts: 1 }],
  "a session half done": async (phone) => [
    [save(sessionDrafts, { id: runDraft((await done(phone)).id), content: "{}" })],
    { run: true },
  ],
  "a session deleted, with its record": async (phone) => {
    const { sessionId } = await one(phone.all(records, "session_id is not null"));
    return [[remove(sessions, String(sessionId))], { deleted: 1 }];
  },
  "a received weigh-in deleted": async (phone) => {
    const received = await one(phone.all(bodyWeights, "source is not null and weight_kg is not null"));
    const empty = { ...received, weightKg: null, fatMassKg: null, muscleMassKg: null, updatedAt: now() };
    return [[save(bodyWeights, empty)], { deleted: 1 }];
  },
};

it.each(Object.keys(does))("%s here keeps this logbook, and is asked about when the site has more", async (name) => {
  const both = await phoneWithCopy();
  const [changes, counted] = await (does[name] as NonNullable<(typeof does)[string]>)(both.phone);
  await both.phone.write(...changes);
  expect(await compared(both)).toMatchObject({ keeps: "phone", here: { ...NOTHING, ...counted } });
  const asked = await compared(
    both,
    site((document) => sessionThere(document, uuid(1), later())),
  );
  expect(asked).toMatchObject({ keeps: "ask", here: { ...NOTHING, ...counted } });
  expect(asked.there.sessions.map(({ id }) => id)).toEqual([uuid(1)]);
});

/** What the athlete does on the site, and what is told of it. */
const doesThere: Readonly<Record<string, readonly [(document: Loose) => void, Loose]>> = {
  "a session corrected": [
    (document) => {
      document.sessions[1].updatedAt = later();
    },
    { sessions: [{ id: "01900000-0000-7000-9000-000000000001" }], records: [], others: 0 },
  ],
  "a session and its PR, once": [
    (document) => {
      sessionThere(document, uuid(1), later());
      document.records.push({ ...document.records[0], id: uuid(2), sessionId: uuid(1), updatedAt: later() });
    },
    { sessions: [{ id: uuid(1) }], records: [], others: 0 },
  ],
  "a record": [
    (document) => document.records.push({ ...document.records[1], id: uuid(2), updatedAt: later() }),
    { sessions: [], records: [{ id: uuid(2) }], others: 0 },
  ],
  "a skill, a weight, a movement and a setting": [
    (document) => {
      document.achievements[0].updatedAt = later();
      document.bodyWeights.push({ ...document.bodyWeights[2], id: uuid(3), measuredOn: "2026-01-20" });
      document.movements.push({ ...document.movements[0], id: uuid(4), nameKey: "tirage", addedByMe: true });
      document.athlete.weeklyTarget = 6;
    },
    { sessions: [], records: [], others: 4 },
  ],
  "a PR put aside": [
    (document) => document.dismissals.push({ ...document.dismissals[0], id: uuid(5), reps: 5 }),
    { sessions: [], records: [], others: 1 },
  ],
};

it.each(Object.keys(doesThere))("%s on the site is told", async (name) => {
  const [change, told] = doesThere[name] as readonly [(document: Loose) => void, Loose];
  const both = await phoneWithCopy();
  expect(await compared(both, site(change))).toMatchObject({ keeps: "site", there: told });
  await both.phone.write(save(sessions, await newSession(both.phone)));
  const asked = await compared(both, site(change));
  expect(asked).toMatchObject({ keeps: "ask", there: told });
  // Left out once, it is not asked again; changed again, it is.
  expect((await compared(both, site(change), asked.there.rows)).keeps).toBe("phone");
});

it("a row that is left out is told again once it changed again", async () => {
  const both = await phoneWithCopy();
  await both.phone.write(save(sessions, await newSession(both.phone)));
  const first = await compared(
    both,
    site((document) => sessionThere(document, uuid(1), "2026-12-01T10:00:00.000Z")),
  );
  const again = site((document) => sessionThere(document, uuid(1), "2026-12-02T10:00:00.000Z"));
  expect((await compared(both, again, first.there.rows)).keeps).toBe("ask");
});

it("the same session corrected on both sides is asked about", async () => {
  for (const [here, there] of [
    [now, later],
    [later, now],
  ]) {
    const both = await phoneWithCopy();
    const { id, ...session } = await one(both.phone.all(sessions, "id = '01900000-0000-7000-9000-000000000001'"));
    await both.phone.write(save(sessions, { ...session, id, updatedAt: here?.() ?? "" }));
    const asked = await compared(
      both,
      site((document) => {
        document.sessions[1].updatedAt = there?.();
      }),
    );
    expect(asked).toMatchObject({ keeps: "ask", here: { sessions: 1 }, there: { sessions: [{ id }] } });
  }
});

it("what was deleted on the site is said only when it is proven", async () => {
  const gone = site((document) => {
    document.sessions.splice(1, 1);
  });
  const both = await phoneWithCopy();
  expect(await compared(both, gone)).toMatchObject({ keeps: "site", deletedThere: 1, here: NOTHING });

  // The app wrote in it since, or a clock was set back: nobody knows, so it counts as noted here.
  const id = "01900000-0000-7000-9000-000000000001";
  const changedAt = (at: string) => [statement("update sessions set changed_at = ? where id = ?", at, id)];
  await both.phone.write(changedAt(now()));
  expect(await compared(both, gone)).toMatchObject({ keeps: "phone", deletedThere: 0, here: { sessions: 1 } });
  await both.phone.write(changedAt(new Date(Date.parse(both.base) - 3 * 60 * 60 * 1000).toISOString()));
  expect(await compared(both, gone)).toMatchObject({ keeps: "phone", deletedThere: 0, here: { sessions: 1 } });
});

it("an entry made under a clock set back is seen all the same", async () => {
  const past = "2025-01-01T10:00:00.000Z";
  const setBack = (table: string, id: string) => [
    statement(`update ${table} set changed_at = ? where id = ?`, past, id),
  ];
  // New here.
  const noted = await phoneWithCopy();
  const session = await newSession(noted.phone, newId(), past);
  await noted.phone.write(save(sessions, session));
  await noted.phone.write(setBack("sessions", session.id));
  expect(await compared(noted)).toMatchObject({ keeps: "phone", here: { sessions: 1 } });

  // Corrected here: its date is older than on the site.
  const corrected = await phoneWithCopy();
  const { id } = await done(corrected.phone);
  await corrected.phone.write(save(sessions, { ...(await done(corrected.phone)), notes: "Ici", updatedAt: past }));
  await corrected.phone.write(setBack("sessions", id));
  expect(await compared(corrected)).toMatchObject({ keeps: "ask", here: { sessions: 1 } });
});

it("one deleted here and corrected there since is on both sides", async () => {
  const both = await phoneWithCopy();
  const id = "01900000-0000-7000-9000-000000000001";
  await both.phone.write(remove(sessions, id));
  const asked = await compared(
    both,
    site((document) => {
      document.sessions[1].updatedAt = later();
    }),
  );
  expect(asked).toMatchObject({ keeps: "ask", here: { deleted: 1 }, there: { sessions: [{ id }] } });
});

it("two logbooks with nothing in common are asked about, and one without an entry is not", async () => {
  const alone = await phoneAlone();
  await alone.phone.write(save(athletes, athleteChooseSex(await alone.phone.athlete(), "women")));
  expect(await compared(alone)).toMatchObject({ keeps: "site", here: NOTHING });

  await alone.phone.write(
    save(bodyWeights, { ...weight, id: newId(), measuredOn: "2026-12-01", createdAt: now(), updatedAt: now() }),
  );
  const asked = await compared(alone);
  expect(asked).toMatchObject({ keeps: "ask", here: { others: 1 }, deletedThere: 0 });
  expect(asked.there.sessions).toHaveLength(4);
});

it("the zone of the phone changes nothing", async () => {
  const zone = process.env.TZ;
  try {
    const both = await phoneWithCopy();
    process.env.TZ = "Pacific/Auckland";
    await pause();
    expect(await compared(both)).toMatchObject({ keeps: "site", here: NOTHING });
    await both.phone.write(save(sessions, await newSession(both.phone)));
    process.env.TZ = "Pacific/Honolulu";
    expect(await compared(both)).toMatchObject({ keeps: "phone", here: { sessions: 1 } });
  } finally {
    if (zone === undefined) delete process.env.TZ;
    else process.env.TZ = zone;
  }
});
