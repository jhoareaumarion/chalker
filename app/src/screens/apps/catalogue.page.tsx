import { useState } from "react";
import { peppy } from "../../bookings/automatically";
import type { PeppyState } from "../../bookings/peppy";
import { AppTile, type AppTileProps } from "../../components/AppTile";
import { BackTitle } from "../../components/BackTitle";
import { SearchField } from "../../components/SearchField";
import { searchKey } from "../../components/searchKey";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { useStore } from "../../store";
import { type ConnectedApp, useConnectedApps } from "./apps";
import { brandWords, catalogue, texts } from "./words";

/** Those to connect, then those to come, then those that are connected. */
const ORDER = { connect: 0, soon: 1, connected: 2 } as const;

const STATE = { lost: "Row.Lost", again: "Row.Again" } as const;

/** Without the phone, in a browser, nothing can be connected. */
function peppyStatus({ connected }: PeppyState): AppTileProps["status"] {
  if (connected === null) return { is: "soon" };
  const href = "#/profile/apps/peppy";
  if (!connected) return { is: "connect", href: `${href}/connect`, text: texts("Connect") };
  return { is: "connected", href, text: texts("State"), link: texts("See"), name: texts("See.Name", "Peppy") };
}

function statusOf(
  app: (typeof catalogue)[number],
  connected: readonly ConnectedApp[],
  ofPeppy: PeppyState,
): AppTileProps["status"] {
  if (app.key === "Peppy") return peppyStatus(ofPeppy);
  if (!app.brand) return { is: "soon" };
  const { name } = brandWords[app.brand];
  const mine = connected.find(({ brand }) => brand === app.brand);
  const href = `#/profile/apps/${app.brand}`;
  if (!mine) return { is: "connect", href: `${href}/connect`, text: texts("Connect") };
  const link = { is: "connected", href, link: texts("See"), name: texts("See.Name", name) } as const;
  return mine.status === "lost" || mine.status === "again"
    ? { ...link, text: texts(STATE[mine.status]), icon: mine.status === "lost" ? "i-warn" : "i-info" }
    : { ...link, text: texts("State") };
}

/** Every app that Chalker can connect or will connect (applis-catalogue.html, 1a of connecter-appli-ecrans.html). */
function Catalogue() {
  const connected = useConnectedApps() ?? [];
  const ofPeppy = useStore(peppy);
  const [typed, setTyped] = useState("");
  const search = typed.trim();
  const tiles = catalogue
    .map((app) => ({
      ...app,
      name: texts(`${app.key}.Name` as "Polar.Name"),
      status: statusOf(app, connected, ofPeppy),
    }))
    .filter(({ name }) => searchKey(name).includes(searchKey(search)))
    .toSorted((a, b) => ORDER[a.status.is] - ORDER[b.status.is]);
  const all = String(catalogue.length);
  const found =
    tiles.length === 0
      ? texts("Search.None", search)
      : tiles.length === 1
        ? texts("Search.One", all, search)
        : texts("Search.Some", String(tiles.length), all, search);
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Title")} />
      <p>{texts("Intro")}</p>
      <SearchField label={texts("Search.Label")} value={typed} onChange={setTyped} />
      <p role="status" className={search ? undefined : "visually-hidden"}>
        {search && found}
      </p>
      {tiles.length > 0 && (
        <ul className="app-tiles">
          {tiles.map(({ key, name, logo, status }) => (
            <AppTile
              key={key}
              name={name}
              brings={texts(`${key}.Brings` as "Polar.Brings")}
              {...(logo && { logo })}
              status={status}
            />
          ))}
        </ul>
      )}
    </div>
  );
}

export default page("/profile/apps", Catalogue);
