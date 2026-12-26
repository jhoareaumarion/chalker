import { expect, it } from "vitest";
import { HomelabError } from "../../src/account/homelab";
import { runDraft } from "../../src/data/sessionDrafts";
import { newTurn } from "../../src/site-copy/turn";
import { Database, save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { mark } from "../../src/storage/mark";
import { IMPORTED, openFile } from "../../src/storage/open";
import { bodyWeights, sessionDrafts, sessions } from "../../src/storage/tables";
import { type Asking, readSwitch, switching } from "../../src/switch/switching";
import { whereIsIt } from "../../src/switch/where";
import { copyCatalogues, type Loose, siteOf } from "../site-copy/made-up-site";
import { weight } from "../storage/made-up";
import { newSqlite } from "../storage/node";
import { phoneWithCopy, sessionThere, site, uuid } from "./sides";

// The whole passage, against a site that keeps the rules of docs/reference/switch-to-the-app.md. The app may be stopped
// at each step: another `switching` on the same database is the app that opens again.

/** The site and the homelab. Their clock is not that of the phone. */
function homelab(document = site()) {
  let version = 1;
  let made = 0;
  const server = {
    document,
    backups: [] as { id: string; receivedAt: string; mark: string }[],
    site: {
      state: "open",
      switchedAt: null,
      switchedWith: null,
      deletionFrom: "2027-02-11",
      deletedAt: null,
      undone: null,
      connectedApps: [],
    } as Loose,
    asked: [] as { copy: string; backup: string }[],
    /** What becomes of the next posts: the request is lost, its answer is, or a proxy answers. */
    fails: [] as ("lost" | "answer" | "proxy" | "signed-out" | "missing")[],
    offline: false,
    clock: Date.parse("2027-01-12T17:00:00.000Z"),
    now() {
      server.clock += 1000;
      return new Date(server.clock).toISOString();
    },
    /** The athlete notes something there. */
    note(change: (document: Loose) => void) {
      version++;
      change(server.document);
    },
    receive(held: string) {
      const one = { id: `backup-${++made}`, receivedAt: server.now(), mark: held };
      server.backups.unshift(one);
      return one;
    },
    export: () => ({ ...server.document, copy: `version ${version}`, exportedAt: server.now() }),
    me: async () => {
      if (server.offline) throw new HomelabError("offline");
      return { site: server.site };
    },
    async post(_: string, value: unknown) {
      const { copy, backup } = value as { copy: string; backup: string };
      server.asked.push({ copy, backup });
      const fails = server.fails.shift();
      if (fails === "lost") throw new HomelabError("offline");
      if (fails === "proxy") throw new HomelabError("unavailable");
      if (fails === "signed-out") throw new HomelabError("signed-out");
      if (fails === "missing") return { status: 404, body: "" };
      const answer = server.answer(copy, backup);
      if (fails === "answer") throw new HomelabError("offline");
      return { status: answer.status, body: JSON.stringify(answer.body) };
    },
    answer(copy: string, backup: string): { status: number; body: object } {
      const refuses = (error: string) => ({ status: 409, body: { error } });
      if (server.site.state !== "open")
        return server.site.switchedWith === backup
          ? { status: 200, body: { site: server.site } }
          : refuses("already_switched");
      if (copy !== `version ${version}`) return refuses("site_changed");
      if (!server.backups.some(({ id }) => id === backup)) return refuses("backup_needed");
      server.site = { ...server.site, state: "switched", switchedAt: server.now(), switchedWith: backup };
      return { status: 200, body: { site: server.site } };
    },
  };
  return server;
}

async function aPhone(server: ReturnType<typeof homelab>, { copied = false } = {}) {
  const { sqlite, phone } = copied
    ? await phoneWithCopy()
    : await newSqlite().then(async (sqlite) => ({ sqlite, phone: new Database(await openFile(sqlite)) }));
  const held = async () => String(Object.values((await phone.query(mark))[0] ?? {})[0]);
  const backups = {
    on: true,
    last: undefined as { id: string; receivedAt: string; size: number; mark?: string } | undefined,
    pressed: 0,
    /** The worker makes one. */
    async make() {
      backups.last = { ...server.receive(await held()), size: 1 };
    },
  };
  /** Of the phone: it outlives the app, and no logbook holds it. */
  const asked: string[] = [];
  const opened = () => {
    const where = whereIsIt(server.me, () => "athlete@exemple.fr", {
      read: () => null,
      write: () => {},
      forget: () => {},
    });
    return switching({
      source: { read: (path) => siteOf(server.export()).source.read(path) },
      sqlite,
      data: async () => phone,
      catalogues: () => copyCatalogues,
      turn: newTurn(),
      where,
      post: server.post,
      asked: { read: () => asked, add: (id) => void asked.push(id) },
      backing: { get: () => backups, now: async () => void backups.pressed++ },
    });
  };
  const note = (measuredOn: string) => {
    const at = new Date().toISOString();
    return phone.write(save(bodyWeights, { ...weight, id: newId(), measuredOn, createdAt: at, updatedAt: at }));
  };
  const noted = (day: string) => phone.count("body_weights", `measured_on = '${day}'`);
  return { sqlite, phone, backups, opened, note, noted, row: () => readSwitch(phone) };
}

/** A phone at screen 7: copied, with a backup of what was copied. */
async function ready(server = homelab()) {
  const phone = await aPhone(server);
  const app = phone.opened();
  await app.start({ first: true });
  expect(app.copy.get()).toEqual({ at: "copied" });
  await phone.backups.make();
  expect((await app.passage())?.next).toBe("confirm");
  return { ...phone, server, app };
}

it("from the copy to the switch, on a new phone", async () => {
  const server = homelab();
  const { phone, backups, opened, row } = await aPhone(server);
  backups.on = false;
  const app = opened();
  expect(await app.passage()).toBeNull();
  await app.start({ first: true });
  expect(await row()).toMatchObject({ first: true, kept: "site", copy: "version 1", askedAt: null });
  expect(await phone.count("sessions")).toBe(4);
  expect((await app.passage())?.next).toBe("key");
  backups.on = true;
  expect((await app.passage())?.next).toBe("backup");
  await backups.make();
  await app.confirm();
  expect(app.asking.get()).toBe("done");
  expect(server.asked).toEqual([{ copy: "version 1", backup: "backup-1" }]);
  expect(await row()).toMatchObject({
    switchedAt: server.site.switchedAt,
    deletionFrom: "2027-02-11",
    backupId: "backup-1",
  });
  expect((await app.passage())?.next).toBe("done");
  // One more backup, without anybody asking: the page starts it, and the mark has moved for the worker.
  expect(backups.pressed).toBe(1);
  expect(backups.last?.mark).not.toBe(String(Object.values((await phone.query(mark))[0] ?? {})[0]));
});

it("an entry made between the backup and « Passer à l’appli » is refused until a backup has it", async () => {
  const { app, note, server, backups, row } = await ready();
  await note("2027-01-05");
  await app.confirm();
  expect(app.asking.get()).toBe("backup");
  expect(server.asked).toEqual([]);
  expect((await row())?.askedAt).toBeNull();
  expect((await app.passage())?.next).toBe("backup");
  await backups.make();
  await app.confirm();
  expect(app.asking.get()).toBe("done");
  expect(server.asked[0]?.backup).toBe("backup-2");
});

it("a backup of the logbook from before the copy is not named, though it arrives after", async () => {
  const server = homelab();
  const { opened, backups, row } = await aPhone(server, { copied: true });
  await backups.make();
  const former = backups.last?.mark ?? "";
  server.note((document) => sessionThere(document, uuid(1), new Date().toISOString()));
  const app = opened();
  await app.start();
  backups.last = { ...server.receive(former), size: 1 };
  expect((await app.passage())?.next).toBe("backup");
  await app.confirm();
  expect(app.asking.get()).toBe("backup");
  expect((await row())?.backupId).toBeNull();
});

it("a backup that this phone cannot vouch for, or older than the copy, is not named", async () => {
  const { app, backups } = await ready();
  const last = backups.last;
  if (!last) throw new Error("There is none");
  const { mark: _, ...unknown } = last;
  for (const one of [unknown, { ...last, receivedAt: "2026-01-01T00:00:00.000Z" }]) {
    backups.last = one;
    expect((await app.passage())?.next).toBe("backup");
  }
});

it.each([
  ["lost", "unconfirmed", "open"],
  ["proxy", "unavailable", "open"],
  ["missing", "unavailable", "open"],
  ["signed-out", "signedOut", "open"],
  ["answer", "done", "switched"],
] as const)("a post that ends in « %s » says %s, and the same question is safe", async (fails, says, state) => {
  const { app, server, row, opened } = await ready();
  server.fails.push(fails);
  await app.confirm();
  expect(app.asking.get()).toBe(says satisfies Asking);
  expect(server.site.state).toBe(state);
  // The app is stopped there, and opens again.
  const again = opened();
  await again.resume();
  expect((await again.passage())?.next).toBe(state === "switched" ? "done" : "ask");
  await again.confirm();
  expect(again.asking.get()).toBe("done");
  expect(new Set(server.asked.map(({ backup }) => backup))).toEqual(new Set(["backup-1"]));
  expect((await row())?.switchedAt).toBe(server.site.switchedAt);
});

it("without a network at all, nobody knows; back on it, the opening finds the switch", async () => {
  const { app, server, row, opened, note, noted, backups } = await ready();
  server.fails.push("answer");
  server.offline = true;
  await app.confirm();
  expect(app.asking.get()).toBe("unconfirmed");
  // Something is noted meanwhile: neither lost, nor in the way.
  await note("2027-01-05");
  const again = opened();
  await again.resume();
  expect((await again.passage())?.next).toBe("ask");
  server.offline = false;
  const back = opened();
  await back.resume();
  expect(back.asking.get()).toBe("done");
  expect(await row()).toMatchObject({ backupId: "backup-1", switchedAt: server.site.switchedAt });
  expect(await noted("2027-01-05")).toBe(1);
  expect(backups.pressed).toBe(1);
});

it("an entry made after the question, whose answer is lost, does not change the question", async () => {
  const { app, server, note, noted } = await ready();
  server.fails.push("lost");
  await app.confirm();
  await note("2027-01-05");
  await app.confirm();
  expect(app.asking.get()).toBe("done");
  expect(server.asked.map(({ backup }) => backup)).toEqual(["backup-1", "backup-1"]);
  expect(await noted("2027-01-05")).toBe(1);
});

it("the site that changed after the copy is copied again, and its entry comes", async () => {
  const { app, server, phone, backups, row } = await ready();
  server.note((document) => sessionThere(document, uuid(1), new Date(Date.now() + 60_000).toISOString()));
  await app.confirm();
  expect(app.asking.get()).toBe("changed");
  expect(await row()).toMatchObject({ askedAt: null, backupId: null });
  await app.start({ first: true });
  expect(app.copy.get()).toEqual({ at: "copied" });
  expect(await phone.find(sessions, uuid(1))).not.toBeNull();
  expect((await app.passage())?.next).toBe("backup");
  await backups.make();
  await app.confirm();
  expect(app.asking.get()).toBe("done");
});

it("a backup that is no longer there is made again", async () => {
  const { app, server, backups, row } = await ready();
  server.backups.length = 0;
  await app.confirm();
  expect(app.asking.get()).toBe("backup");
  expect(await row()).toMatchObject({ askedAt: null, backupId: null });
  await backups.make();
  await app.confirm();
  expect(app.asking.get()).toBe("done");
});

it("a switch made on another phone ends the passage of this one, and keeps its logbook", async () => {
  const { app, server, phone, row } = await ready();
  server.site = { ...server.site, state: "switched", switchedAt: server.now(), switchedWith: "of-another" };
  await app.confirm();
  expect(app.asking.get()).toBe("elsewhere");
  expect(await row()).toMatchObject({ first: true, switchedAt: null });
  expect(await phone.count("sessions")).toBe(4);
  await app.start();
  expect(app.copy.get()).toEqual({ at: "elsewhere" });
});

it("pressed twice, it is asked once", async () => {
  const { app, server } = await ready();
  await Promise.all([app.confirm(), app.confirm()]);
  await app.confirm();
  expect(server.asked).toHaveLength(1);
  expect(app.asking.get()).toBe("done");
});

it("a switch that the site undid is no passage any more", async () => {
  const { app, server } = await ready();
  await app.confirm();
  const { switchedAt } = server.site;
  const undone = {
    ...server.site,
    state: "open",
    switchedAt: null,
    switchedWith: null,
    undone: { at: server.now(), switchedAt },
  };
  expect((await app.passage(undone))?.next ?? null).toBeNull();
  expect((await app.passage({ ...undone, undone: { at: server.now(), switchedAt: server.now() } }))?.next).toBe("done");
});

it("asks which logbook to keep, and does what was answered", async () => {
  for (const kept of ["site", "phone"] as const) {
    const server = homelab();
    const { phone, opened, note, noted, row } = await aPhone(server, { copied: true });
    await note("2027-01-05");
    server.note((document) => sessionThere(document, uuid(1), new Date(Date.now() + 60_000).toISOString()));
    const app = opened();
    await app.start();
    expect(app.copy.get()).toMatchObject({ at: "choose", comparison: { here: { others: 1 } } });
    await app.choose(kept);
    expect(app.copy.get()).toEqual({ at: "copied" });
    expect((await row())?.kept).toBe(kept);
    expect(await noted("2027-01-05")).toBe(kept === "phone" ? 1 : 0);
    expect((await phone.find(sessions, uuid(1))) === null).toBe(kept === "phone");
  }
});

it("asks again when something was noted since the question", async () => {
  const server = homelab();
  const { opened, note, noted } = await aPhone(server, { copied: true });
  await note("2027-01-05");
  server.note((document) => sessionThere(document, uuid(1), new Date(Date.now() + 60_000).toISOString()));
  const app = opened();
  await app.start();
  await note("2027-01-06");
  await app.choose("site");
  expect(app.copy.get()).toMatchObject({ at: "choose", comparison: { here: { others: 2 } } });
  expect(await noted("2027-01-05")).toBe(1);
  await app.choose("site");
  expect(app.copy.get()).toEqual({ at: "copied" });
});

it("never replaces a logbook while a session is being run", async () => {
  const server = homelab();
  const { phone, opened, row } = await aPhone(server, { copied: true });
  server.note((document) => sessionThere(document, uuid(1), new Date(Date.now() + 60_000).toISOString()));
  const [session] = await phone.all(sessions, "is_planned = 0");
  await phone.write(save(sessionDrafts, { id: runDraft(session?.id ?? ""), content: "{}" }));
  const app = opened();
  await app.start();
  expect(app.copy.get()).toMatchObject({ at: "choose", comparison: { here: { run: true } } });
  await app.choose("site");
  expect(app.copy.get()).toEqual({ at: "run" });
  expect(await phone.count("session_drafts")).toBe(1);
  expect(await row()).toBeNull();
});

it("says what stops the copy, and leaves nothing behind", async () => {
  const aside = async (sqlite: Awaited<ReturnType<typeof aPhone>>["sqlite"]) => {
    const file = await sqlite.open(IMPORTED);
    const tables = (await file.query("select name from sqlite_schema")).length;
    await file.close();
    await sqlite.remove(IMPORTED);
    return tables;
  };
  const server = homelab();
  const { opened, sqlite, phone } = await aPhone(server, { copied: true });
  const app = opened();
  server.offline = true;
  await app.start();
  expect(app.copy.get()).toMatchObject({ at: "failed", problem: "network" });
  server.offline = false;
  server.site.state = "none";
  await app.start();
  expect(app.copy.get()).toEqual({ at: "empty" });
  server.site.state = "open";
  // A set that the site counts and does not give.
  server.document.check.counts.strength_sets++;
  await app.start();
  expect(app.copy.get()).toMatchObject({ at: "difference", kept: "site", differences: [{ area: "content" }] });
  expect(await aside(sqlite)).toBe(0);
  server.document.check.counts.strength_sets--;
  const stopped = app.start();
  app.leave();
  await stopped;
  expect(app.copy.get()).toEqual({ at: "none" });
  expect(await aside(sqlite)).toBe(0);
  expect(await readSwitch(phone)).toBeNull();
});

it("stopped before the choice, it copies and asks again", async () => {
  const server = homelab();
  const { opened, note, noted, row } = await aPhone(server, { copied: true });
  await note("2027-01-05");
  server.note((document) => sessionThere(document, uuid(1), new Date(Date.now() + 60_000).toISOString()));
  await opened().start();
  const again = opened();
  expect(await row()).toBeNull();
  await again.start();
  expect(again.copy.get().at).toBe("choose");
  expect(await noted("2027-01-05")).toBe(1);
});

it("a lost answer is looked up again when the app comes back", async () => {
  const { app, server } = await ready();
  server.fails.push("answer");
  server.offline = true;
  await app.confirm();
  await app.resume();
  expect(app.asking.get()).toBe("unconfirmed");
  server.offline = false;
  await app.resume();
  expect(app.asking.get()).toBe("done");
  expect(server.asked).toHaveLength(1);
});

/** The request is given up, a new copy is made here, and only then does the site handle it. */
async function lateSwitch() {
  const all = await ready();
  const { app, server, note, noted, phone } = all;
  server.fails.push("lost");
  await app.confirm();
  expect(app.asking.get()).toBe("unconfirmed");
  await note("2027-01-05");
  await app.start({ first: true });
  expect(app.copy.get().at).toBe("copied");
  expect((await all.row())?.askedAt).toBeNull();
  server.answer("version 1", "backup-1");
  expect(server.site.switchedWith).toBe("backup-1");
  const isWhole = async () => {
    expect(await noted("2027-01-05")).toBe(1);
    expect(await phone.count("sessions")).toBe(4);
    expect(await all.row()).toMatchObject({ switchedAt: server.site.switchedAt, backupId: "backup-1" });
    expect(all.backups.pressed).toBe(1);
  };
  return { ...all, isWhole };
}

it("a request given up and done late is ours, after a new copy: the opening finds it", async () => {
  const { opened, isWhole } = await lateSwitch();
  const again = opened();
  await again.resume();
  expect(again.asking.get()).toBe("done");
  await isWhole();
});

it("a request given up and done late is ours, after a new copy: so do the next press and the next copy", async () => {
  const pressed = await lateSwitch();
  await pressed.backups.make();
  await pressed.app.confirm();
  expect(pressed.app.asking.get()).toBe("done");
  await pressed.isWhole();

  const copied = await lateSwitch();
  await copied.app.start({ first: true });
  expect(copied.app.asking.get()).toBe("done");
  await copied.isWhole();
});

it("a phone that restored the backup of another one does not take its request for its own", async () => {
  const { server, sqlite: _, ...one } = await ready();
  server.fails.push("lost");
  await one.app.confirm();
  server.answer("version 1", "backup-1");
  const other = await aPhone(server, { copied: true });
  const app = other.opened();
  await app.start();
  expect(app.copy.get()).toEqual({ at: "elsewhere" });
  expect(await other.phone.count("sessions")).toBeGreaterThan(0);
});

it("on a first opening, the copy that waits is no logbook until the athlete says so", async () => {
  const { app, server, phone, row } = await ready();
  server.site = { ...server.site, state: "switched", switchedAt: server.now(), switchedWith: "of-another" };
  await app.confirm();
  expect(app.asking.get()).toBe("elsewhere");
  expect(await row()).toMatchObject({ first: true, switchedAt: null });
  expect(await app.giveUp()).toBe("kept"); // the site may have nothing left
  expect(await phone.count("sessions")).toBe(4);
  expect(await app.keepCopy()).toBe(true);
  expect(await row()).toBeNull();
  expect(await phone.count("sessions")).toBe(4);
  expect(await app.keepCopy()).toBe(false);
});

it("gives the copy up for a new logbook, only while the site is the logbook", async () => {
  const { app, server, phone, note, row } = await ready();
  server.offline = true;
  expect(await app.giveUp()).toBe("offline");
  server.offline = false;
  await note("2027-01-05");
  expect(await app.giveUp()).toBe("kept");
  expect(await phone.count("sessions")).toBe(4);
  const other = await ready();
  expect(await other.app.giveUp()).toBe("done");
  expect(await other.row()).toBeNull();
  expect(await other.phone.count("sessions")).toBe(0);
  expect(await other.phone.count("athletes")).toBe(0);
  expect(await row()).not.toBeNull();
});
