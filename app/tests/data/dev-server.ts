import { mkdtempSync, rmSync } from "node:fs";
import type { IncomingMessage, ServerResponse } from "node:http";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { today } from "../../src/clock";
import type { SqliteFile, Statement, Value } from "../../src/storage/sqlite";
import { nodeSqlite } from "../storage/node";
import { yearsIn } from "./file";

type Asked = ["open" | "close" | "remove", string] | ["query", string, string, Value[]];
type AskedToRun = ["run", string, Statement[]] | ["runAlone", string, Statement];

/**
 * The made-up years behind `npm run dev`, up to today: made before the server answers, as a page waits for its data to
 * draw anything (vite.config.ts), and kept until it stops.
 * `CHALKER_YEARS=0` gives the empty database of a new athlete.
 */
export async function devDatabase(years = Number(process.env.CHALKER_YEARS ?? 3)) {
  const folder = mkdtempSync(join(tmpdir(), "chalker-dev-"));
  const sqlite = nodeSqlite(folder);
  const files = new Map<string, SqliteFile>();
  await yearsIn(folder, today(), years);

  async function answer([method, name, ...given]: Asked | AskedToRun): Promise<unknown> {
    if (method === "open") {
      // As on the phone, the page may have been loaded again without closing it.
      await files.get(name)?.close();
      const file = await sqlite.open(name);
      files.set(name, file);
      return file.path;
    }
    const file = files.get(name);
    if (method === "close" || method === "remove") {
      files.delete(name);
      await file?.close();
      return method === "remove" ? sqlite.remove(name) : undefined;
    }
    if (!file) throw new Error(`${name} is not open`);
    if (method === "query") return file.query(...(given as [string, Value[]]));
    return method === "run" ? file.run(given[0] as Statement[]) : file.runAlone(given[0] as Statement);
  }

  return {
    async handle(request: IncomingMessage, response: ServerResponse) {
      // A page from elsewhere cannot send this type without the server allowing it, and it does not.
      if (request.method !== "POST" || request.headers["content-type"] !== "application/json") {
        response.writeHead(400).end();
        return;
      }
      try {
        const chunks: Buffer[] = [];
        for await (const chunk of request) chunks.push(chunk);
        const asked = JSON.parse(Buffer.concat(chunks).toString());
        response.end(JSON.stringify((await answer(asked)) ?? null));
      } catch (error) {
        response.writeHead(500).end(String(error));
      }
    },
    remove: () => rmSync(folder, { recursive: true, force: true }),
  };
}
