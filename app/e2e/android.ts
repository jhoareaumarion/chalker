import type { Page } from "@playwright/test";
import { Database, save } from "../src/storage/database";
import { openFile } from "../src/storage/open";
import type { Sqlite, SqliteFile } from "../src/storage/sqlite";
import { athletes } from "../src/storage/tables";
import { nodeSqlite } from "../tests/storage/node";

/** What Google Play answers, in the numbers of src/update/googlePlay.ts. */
export interface Play {
  status?: number;
  availability?: number;
  priority?: number;
}

/**
 * Stands in for the Android side of Capacitor: the app believes it is on a phone. Google Play has `version`, or nothing
 * at all, as for an app installed from an APK. The data is in `sqlite`: open it there to fill it or to read it, with
 * `openFile` and `Database` of src/storage/. Without one, a logbook has begun and has nothing in it yet.
 */
export async function android(page: Page, version?: Play, given?: Sqlite) {
  const sqlite = given ?? (await begun(nodeSqlite()));
  await page.exposeFunction("sqlitePlugin", sqlitePlugin(sqlite));
  await page.addInitScript((given) => {
    const listeners: Record<string, (data: unknown) => void> = {};
    const phone = {
      version: given,
      answer: -1,
      back: false,
      calls: [] as string[],
      say: (name: string, data: unknown = {}) => listeners[name]?.(data),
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
          { name: "Backup", methods: [promise("remove")] },
          { name: "PlayUpdate", methods: [callback, promise("check"), promise("start"), promise("restart")] },
        ],
        nativePromise: async (plugin: string, method: string, options: object) => {
          if (plugin === "CapacitorSQLite" || plugin === "DatabaseFile") {
            return (window as unknown as { sqlitePlugin: (...given: unknown[]) => unknown }).sqlitePlugin(
              method,
              options,
            );
          }
          phone.calls.push(method);
          return answers[method]?.(options ?? {});
        },
        nativeCallback: async (
          _: string,
          _method: string,
          { eventName }: { eventName: string },
          listener: () => void,
        ) => {
          listeners[eventName] = listener;
          return eventName;
        },
      },
    });
  }, version);

  type Phone = {
    version: Play | undefined;
    answer: number;
    back: boolean;
    calls: string[];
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
    /** The app goes behind, then comes back to the front. */
    leaveAndReturn: () => page.evaluate(() => document.dispatchEvent(new Event("visibilitychange"))),
  };
}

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
