// @vitest-environment happy-dom
import { act } from "react";
import { createRoot } from "react-dom/client";
import { expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { useData } from "../../src/data/useData";
import { back, open } from "../../src/navigation";
import { makeCopy } from "../../src/site-copy/copy";
import { Database } from "../../src/storage/database";
import { IMPORTED, openFile } from "../../src/storage/open";
import { sessions } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";
import { copyCatalogues, siteOf } from "./made-up-site";

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));
vi.mock("../../src/pages", () => ({
  pageAt: (address: string) => ({ address, slots: {}, Content: address === "/" ? Home : Over }),
}));

const readSessions = async (data: Database) => (await data.all(sessions)).length;
const Home = () => <h1>{`home ${useData(readSessions)}`}</h1>;
const Over = () => <h1>{`over ${useData(readSessions)}`}</h1>;

const shows = (text: string) =>
  act(() => vi.waitFor(() => expect(document.querySelector("#contenu")?.textContent).toBe(text)));

it("a page shows the logbook put in place under it, on screen at once and hidden on return", async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  const sqlite = nodeSqlite();
  const data = new Database(await openFile(sqlite));
  storage.data = Promise.resolve(data);
  const root = createRoot(document.body.appendChild(document.createElement("div")));
  await act(() => root.render(<App />));
  await shows("home 0");
  await act(() => open("/over"));
  await shows("over 0");

  await makeCopy(siteOf().source, sqlite, copyCatalogues, () => {}, new AbortController().signal);
  await shows("over 0"); // aside: nothing has changed here
  await act(() => data.replaceWith(sqlite, IMPORTED));
  await shows("over 4");
  await act(() => back());
  await shows("home 4");

  await act(() => root.unmount());
  await data.close();
});
