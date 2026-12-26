import type { Page } from "@playwright/test";
import type { PostTo, Problem } from "../src/account/phone";
import type { BackupFiles } from "../src/backup/backup";
import type { BackupProblem, BackupState, StoredBackup } from "../src/backup/phone";
import { Database, save } from "../src/storage/database";
import { mark } from "../src/storage/mark";
import { NAME, openFile } from "../src/storage/open";
import type { Sqlite, SqliteFile } from "../src/storage/sqlite";
import { athletes } from "../src/storage/tables";
import { newFiles } from "../tests/backup/node-files";
import { nodeSqlite } from "../tests/storage/node";

/** What Google Play answers, in the numbers of src/update/googlePlay.ts. */
export interface Play {
  status?: number;
  availability?: number;
  priority?: number;
}

/** The backups as Backup.java shows them; off when nothing is given. */
export interface Backups {
  state?: BackupState;
  /** The recovery key that the phone already has. */
  key?: string;
  /** What the homelab has. */
  stored?: StoredBackup[];
  /** The files of `stored`, one for each; the first one is the newest. */
  files?: { path: string; size: number; sha256: string }[];
  /** Why the next one does not arrive. */
  receives?: string;
  /** What the file of the key holds. */
  keyFile?: string;
  /** Why the next one fails. */
  fails?: BackupProblem;
  /** A file was saved with the key. */
  used?: boolean;
}

/** The files of the athlete's own, as LogbookFiles.java shows them. */
export interface Files {
  /** What each « Choisir » gives in turn: a file at this path, or one that is not a backup. */
  chooses?: ({ path: string } | "not-a-backup")[];
}

/** The homelab as Account.java shows it: who is signed in, and what a sign-in and each address answer. */
export interface Homelab {
  name?: string | undefined;
  backups?: Backups;
  files?: Files;
  signIn?: { result: "signed-in" | "left" | "refused"; name?: string } | { problem: Problem };
  /** Why a sign-out fails. */
  signOut?: { problem: Problem };
  /** After its pieces, an answer ends, is cut by a problem, or says nothing more (`waits`). */
  answers?: Record<
    string,
    { problem: Problem } | { status?: number; pieces: string[]; cut?: Problem; waits?: boolean }
  >;
  /** What each address answers to what the app sends, in turn. */
  posts?: Partial<Record<PostTo, ({ problem: Problem } | { status: number; body: object })[]>>;
}

/**
 * Stands in for the Android side of Capacitor: the app believes it is on a phone. Google Play has `version`, or nothing
 * at all, as for an app installed from an APK. The data is in `sqlite`: open it there to fill it or to read it, with
 * `openFile` and `Database` of src/storage/. Without one, a logbook has begun and has nothing in it yet.
 */
export async function android(page: Page, version?: Play, given?: Sqlite, homelab: Homelab = {}) {
  const sqlite = given ?? (await begun(nodeSqlite()));
  await page.exposeFunction("sqlitePlugin", sqlitePlugin(sqlite));
  await page.exposeFunction("openBackup", openBackup);
  await page.exposeFunction("markOfLogbook", async () => {
    const file = await sqlite.open(NAME);
    const [row] = await file.query(mark);
    await file.close();
    return String(Object.values(row ?? {})[0]);
  });
  await page.addInitScript(
    ({ given, homelab }) => {
      const listeners: Record<string, (data: unknown) => void> = {};
      const phone = {
        version: given,
        answer: -1,
        back: false,
        calls: [] as string[],
        notifications: { allowed: true, toAsk: false },
        homelab,
        /** What the app sent. */
        posted: [] as { to: string; body: string }[],
        /** The file that was last saved. */
        saved: { name: "", text: "" },
        say: (name: string, data: unknown = {}) => listeners[name]?.(data),
      };
      const refuse = (problem: string) => {
        throw Object.assign(new Error(problem), { code: problem });
      };
      const changed = (name?: string) => {
        phone.homelab.name = name;
        phone.say("changed", name === undefined ? {} : { name });
      };
      const bodies = new Map<number, { pieces: string[]; cut?: string; waits?: boolean }>();
      const account: Record<string, (options: { id: number; path: string; to: string; body: string }) => unknown> = {
        open: () => (phone.homelab.name === undefined ? {} : { name: phone.homelab.name }),
        signIn: () => {
          const end = phone.homelab.signIn ?? { result: "signed-in" as const, name: "athlete@exemple.fr" };
          if ("problem" in end) return refuse(end.problem);
          if (end.result === "signed-in") changed(end.name);
          return end;
        },
        signOut: () => (phone.homelab.signOut ? refuse(phone.homelab.signOut.problem) : changed()),
        openSite: () => {},
        post: ({ to, body }) => {
          phone.posted.push({ to, body });
          const answer = phone.homelab.posts?.[to as PostTo]?.shift() ?? { problem: "unavailable" };
          if ("problem" in answer) return refuse(answer.problem);
          return { status: answer.status, body: JSON.stringify(answer.body) };
        },
        request: ({ id, path }) => {
          const answer = phone.homelab.answers?.[path] ?? { problem: "unavailable" };
          if ("problem" in answer) return refuse(answer.problem);
          bodies.set(id, { ...answer, pieces: [...answer.pieces] });
          return { id, status: answer.status ?? 200, type: "application/json" };
        },
        read: ({ id }) => {
          const body = bodies.get(id);
          const piece = body?.pieces.shift();
          if (piece !== undefined) return { piece: btoa(String.fromCharCode(...new TextEncoder().encode(piece))) };
          if (body?.waits) return new Promise(() => {});
          return body?.cut ? refuse(body.cut) : {};
        },
        close: ({ id }) => void bodies.delete(id),
      };
      const backups = {
        stored: [],
        ...homelab.backups,
        state: homelab.backups?.state ?? { on: false, ended: 0, late: false },
      };
      const nextBackup = async () => {
        const mark = await (window as unknown as { markOfLogbook: () => Promise<string> }).markOfLogbook();
        const { failed, last, running, ...state } = backups.state;
        const one = { id: "made", receivedAt: new Date().toISOString(), size: 4_000_000, mark };
        if (!backups.fails) backups.stored.unshift(one);
        backups.state = {
          ...state,
          ended: state.ended + 1,
          ...(backups.fails ? { failed: backups.fails, ...(last && { last }) } : { last: one, late: false }),
        };
        listeners["Backup.changed"]?.({});
      };
      const listFiles = () => backups.stored.map((one, at) => ({ ...one, sha256: "", ...backups.files?.[at] }));
      type Given = { candidate: string; erase: boolean; id: string; key?: string; account: string; receivedAt: string };
      const backup: Record<string, (options: Given) => unknown> = {
        restorable: () => (phone.homelab.name === undefined ? refuse("signed-out") : { backups: listFiles() }),
        receive: ({ id }) => {
          if (backups.receives) return refuse(backups.receives);
          const file = listFiles().find((one) => one.id === id);
          listeners["Backup.received"]?.({ done: file?.size, total: file?.size });
          return { path: file && "path" in file ? file.path : "" };
        },
        stopReceiving: () => {},
        open: async (options) => {
          const given = { ...options, ...("kept" in options && { key: backups.key }) };
          const code = await (
            window as unknown as { openBackup: (given: object) => Promise<string | null> }
          ).openBackup(given);
          if (code) refuse(code);
        },
        restoring: () => {},
        notRestored: () => {},
        restored: ({ id, receivedAt, key }) => {
          const ownKey = key !== undefined && backups.key !== undefined && key !== backups.key;
          if (key !== undefined && !ownKey) backups.key = key;
          backups.state = { on: true, ended: 0, late: false, last: { id, receivedAt, size: 1 } };
          return { ...backups.state, ownKey };
        },
        takeOver: () => {
          setTimeout(nextBackup, 50);
          return backups.state;
        },
        openKeyFile: () => (backups.keyFile === undefined ? {} : { text: backups.keyFile }),
        follow: () => backups.state,
        state: () => backups.state,
        setUpKey: ({ candidate }) => {
          backups.key ??= candidate;
          return { key: backups.key };
        },
        showKey: () => (backups.key ? { key: backups.key } : refuse("no-key")),
        turnOn: () => {
          backups.state = { ...backups.state, on: true };
          setTimeout(nextBackup, 50);
          return backups.state;
        },
        now: () => void setTimeout(nextBackup, 50),
        turnOff: ({ erase }) => {
          if (erase) backups.stored = [];
          backups.state = { on: false, ended: 0, late: false };
          return backups.state;
        },
        list: () => ({ backups: backups.stored }),
        hideKey: () => {},
        typeKey: () => {},
        copyKey: () => {},
        saveKey: () => ({ saved: true }),
        keepKey: () => backups.state,
        copied: () => {},
        make: () => ({}),
        remove: () => {},
        forget: () => {
          delete backups.key;
        },
      };
      let source = "";
      const logbookFile: Record<string, (options: { name?: string; text?: string; last?: boolean }) => unknown> = {
        key: () => ({ kept: backups.used === true, lost: false }),
        chooseDestination: ({ name }) => {
          phone.saved = { name: name ?? "", text: "" };
          return { chosen: true };
        },
        write: ({ text, last }) => {
          phone.saved.text += text;
          return last ? { name: phone.saved.name } : {};
        },
        writeBackup: () => {
          backups.used = true;
          return { name: phone.saved.name };
        },
        discard: () => {},
        chooseSource: () => {
          const next = phone.homelab.files?.chooses?.shift();
          if (next === undefined) return { chosen: false };
          if (next === "not-a-backup") return refuse(next);
          source = next.path;
          return { chosen: true };
        },
        receive: () => ({ path: source }),
        stopReceiving: () => {},
      };
      const promise = (name: string) => ({ name, rtype: "promise" });
      const callback = { name: "addListener", rtype: "callback" };
      const answers: Record<string, (options: { enabled?: boolean }) => unknown> = {
        toggleBackButtonHandler: ({ enabled }) => {
          phone.back = enabled === true;
        },
        check: () => {
          if (!phone.version) throw new Error("ERROR_APP_NOT_OWNED");
          return {
            status: 0,
            done: 0,
            total: 0,
            error: 0,
            availability: 2,
            priority: 5,
            flexible: true,
            ...phone.version,
          };
        },
        start: () => ({ answer: phone.answer }),
        restart: () => {},
        // The service of a run does not start: the app is alone.
        show: () => refuse("unavailable"),
        current: () => ({ run: null }),
        notifications: () => phone.notifications,
        goWithout: () => {
          phone.notifications = { allowed: false, toAsk: false };
        },
      };
      Object.assign(window, {
        phone,
        androidBridge: {},
        Capacitor: {
          PluginHeaders: [
            { name: "App", methods: [callback, promise("toggleBackButtonHandler")] },
            {
              name: "CapacitorSQLite",
              methods: ["createConnection", "closeConnection", "open", "getUrl", "query", "executeSet"].map(promise),
            },
            { name: "DatabaseFile", methods: [promise("remove")] },
            { name: "ScreenOn", methods: [promise("keepOn")] },
            { name: "MusicLower", methods: [promise("forBeep")] },
            {
              name: "RunTimer",
              methods: [
                callback,
                ...["show", "leave", "current", "notifications", "askNotifications", "goWithout"].map(promise),
              ],
            },
            { name: "Account", methods: [callback, ...Object.keys(account).map(promise)] },
            { name: "Connections", methods: [callback, ...["open", "forget"].map(promise)] },
            { name: "PeppyCalendar", methods: [promise("state"), promise("disconnect")] },
            { name: "Backup", methods: [callback, promise("removeListener"), ...Object.keys(backup).map(promise)] },
            { name: "LogbookFile", methods: Object.keys(logbookFile).map(promise) },
            { name: "PlayUpdate", methods: [callback, promise("check"), promise("start"), promise("restart")] },
          ],
          nativePromise: async (plugin: string, method: string, options: object) => {
            if (plugin === "CapacitorSQLite" || plugin === "DatabaseFile") {
              return (window as unknown as { sqlitePlugin: (...given: unknown[]) => unknown }).sqlitePlugin(
                method,
                options,
              );
            }
            if (plugin === "Account") {
              const another = (options as { another?: boolean } | undefined)?.another === true;
              phone.calls.push(`${plugin}.${method}${another ? " another" : ""}`);
              return account[method]?.(options as { id: number; path: string; to: string; body: string });
            }
            // Nothing is connected.
            if (plugin === "Connections") return method === "open" ? { polar: "none", withings: "none" } : undefined;
            if (plugin === "PeppyCalendar") return { connected: false };
            if (plugin === "Backup") {
              phone.calls.push(`${plugin}.${method}`);
              return backup[method]?.(options as Given);
            }
            if (plugin === "LogbookFile") {
              phone.calls.push(`${plugin}.${method}`);
              return logbookFile[method]?.(options as { name?: string });
            }
            phone.calls.push(method);
            return answers[method]?.(options ?? {});
          },
          nativeCallback: async (
            plugin: string,
            _method: string,
            { eventName }: { eventName: string },
            listener: () => void,
          ) => {
            listeners[plugin === "Backup" || plugin === "Connections" ? `${plugin}.${eventName}` : eventName] =
              listener;
            return eventName;
          },
        },
      });
    },
    { given: version, homelab },
  );

  type Phone = {
    version: Play | undefined;
    answer: number;
    back: boolean;
    calls: string[];
    notifications: { allowed: boolean; toAsk: boolean };
    homelab: Homelab;
    saved: { name: string; text: string };
    posted: { to: string; body: string }[];
    say: (name: string, data?: unknown) => void;
  };
  const inPage = <Argument, Result>(does: (phone: Phone, argument: Argument) => Result, argument: Argument) =>
    page.evaluate(`(${does})(window.phone, ${JSON.stringify(argument) ?? "undefined"})`) as Promise<Result>;
  return {
    backIsOurs: () => inPage((phone) => phone.back, null),
    back: () => inPage((phone) => phone.say("backButton"), null),
    /** What Google Play says during a download. */
    progress: (data: object) =>
      inPage((phone, more) => phone.say("progress", { done: 0, total: 0, error: 0, ...more }), data),
    /** What the athlete answers in the window of Google Play: -1 accepts, 0 refuses. */
    answers: (answer: number) =>
      inPage((phone, given) => {
        phone.answer = given;
      }, answer),
    calls: () => inPage((phone) => phone.calls, null),
    saved: () => inPage((phone) => phone.saved, null),
    posted: () => inPage((phone) => phone.posted, null),
    /** Whether Android shows the notifications, and whether it is still to ask. */
    notificationsAre: (state: { allowed: boolean; toAsk: boolean }) =>
      inPage((phone, given) => {
        phone.notifications = given;
      }, state),
    /** What the homelab answers from now on. */
    homelabIs: (homelab: Homelab) =>
      inPage((phone, given) => {
        phone.homelab = given;
      }, homelab),
    /** The app goes behind, then comes back to the front. */
    leaveAndReturn: () => page.evaluate(() => document.dispatchEvent(new Event("visibilitychange"))),
  };
}

/** What Backup.java does of `open`, on the disk of the test: the code of its refusal, or null. */
const openBackup = async (options: Parameters<BackupFiles["open"]>[0]): Promise<string | null> => {
  try {
    await newFiles().open(options);
    return null;
  } catch (error) {
    return (error as { code?: string }).code ?? String(error);
  }
};

/** With the settings of an athlete who chose « Commencer un nouveau carnet ». */
export async function begun(sqlite: Sqlite) {
  const database = new Database(await openFile(sqlite));
  await database.write(save(athletes, await database.athlete()));
  await database.close();
  return sqlite;
}

/** The plugins of the database, as src/storage/android.ts calls it, on the SQLite of Node. */
function sqlitePlugin(sqlite: Sqlite) {
  const files = new Map<string, SqliteFile>();
  interface Options {
    database: string;
    statement: string;
    values: string[];
    set: { statement: string; values: string[] }[];
    transaction: boolean;
  }
  const answers: Record<string, (name: string, options: Options) => Promise<unknown>> = {
    createConnection: async () => {},
    open: async (name) => void files.set(name, await sqlite.open(name)),
    closeConnection: async (name) => {
      await files.get(name)?.close();
      files.delete(name);
    },
    getUrl: async (name) => ({ url: `file://${files.get(name)?.path}` }),
    query: async (name, { statement, values }) => ({ values: await files.get(name)?.query(statement, values) }),
    executeSet: async (name, { set, transaction }) => {
      const statements = set.map(({ statement, values }) => ({ sql: statement, values }));
      if (transaction) await files.get(name)?.run(statements);
      else for (const statement of statements) await files.get(name)?.runAlone(statement);
    },
    remove: (name) => sqlite.remove(name),
  };
  return (method: string, options: Options) => answers[method]?.(options.database, options);
}
