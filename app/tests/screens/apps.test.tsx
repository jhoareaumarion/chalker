// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { followAccount } from "../../src/account/account";
import { followConnections } from "../../src/connections/connections";
import type { Brand, Connections, ConnectResult, Withdrawal } from "../../src/connections/phone";
import { logbook } from "../../src/logbook";
import { followLinks, places, restart } from "../../src/navigation";
import { followReadings, readings } from "../../src/readings/automatically";
import { forgetPutOff } from "../../src/readings/put-off";
import { newAthlete } from "../../src/rules/athlete";
import { AppsToReconnect } from "../../src/screens/apps/AppsToReconnect";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes, type BrandReading, brandReadings } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";

// Connecting Polar and Withings, on a real database and a phone made up here: the states of the mockup
// connecter-appli-ecrans.html, whose numbers are in the names.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));
vi.mock("../../src/clock", async (original) => ({
  ...(await original<typeof import("../../src/clock")>()),
  timeZone: () => "Europe/Paris",
}));
vi.mock("@capacitor/core", async (original) => ({
  ...(await original<typeof import("@capacitor/core")>()),
  Capacitor: { isNativePlatform: () => true },
}));

type Listener = (given: never) => void;
const phone = vi.hoisted(() => ({
  states: { polar: "none", withings: "none" } as Record<string, string>,
  listeners: new Map<string, (given: never) => void>(),
  connect: (): Promise<{ result: string }> => Promise.resolve({ result: "connected" }),
  withdrawal: "done",
  fails: false,
  answer: (_: string): { status: number; body: string } | { problem: string } => ({ problem: "offline" }),
}));
const tell = (name: string, given: unknown) => phone.listeners.get(name)?.(given as never);
const refused = (code: string) => Promise.reject(Object.assign(new Error(code), { code }));
const becomes = (states: Partial<Connections>) => {
  phone.states = { ...phone.states, ...states };
  tell("brands", phone.states);
};
vi.mock("../../src/connections/phone", () => ({
  connectionsPhone: {
    open: async () => phone.states,
    connect: async ({ brand }: { brand: Brand }) => {
      const end = await phone.connect();
      if (end.result === "connected") becomes({ [brand]: "connected" });
      return end;
    },
    ask: async ({ path }: { path: string }) => {
      const answer = phone.answer(path);
      return "problem" in answer ? refused(answer.problem) : answer;
    },
    disconnect: async ({ brand }: { brand: Brand }) => {
      if (phone.fails) return refused("unavailable");
      becomes({ [brand]: "none" });
      return { withdrawal: phone.withdrawal as Withdrawal };
    },
    addListener: async (name: string, listener: Listener) => {
      phone.listeners.set(name === "changed" ? "brands" : name, listener);
    },
  },
}));
const homelab = vi.hoisted(() => ({
  name: "athlete@exemple.fr" as string | undefined,
  signIn: { result: "signed-in" },
}));
const signedIn = () => (homelab.name === undefined ? {} : { name: homelab.name });
vi.mock("../../src/account/phone", () => ({
  phone: {
    open: async () => signedIn(),
    signIn: async () => {
      if (homelab.signIn.result === "signed-in") {
        homelab.name = "athlete@exemple.fr";
        tell("account", signedIn());
      }
      return { name: "autre@exemple.fr", ...homelab.signIn };
    },
    addListener: async (_: string, listener: Listener) => void phone.listeners.set("account", listener),
  },
}));

const LIMIT = 20_000;
vi.setConfig({ testTimeout: 3 * LIMIT, hookTimeout: LIMIT });

let data: Database;
let root: Root;
const onScreen = () => document.querySelector("#contenu");
const plain = (text: string | null | undefined) => text?.replace(/\s+/g, " ") ?? "";
const text = () => plain(onScreen()?.textContent);
/** What React draws is put on the page at the end of each `act`. */
const waitFor = (expected: () => unknown) =>
  vi.waitFor(async () => {
    await act(async () => {});
    await expected();
  }, LIMIT);
const shows = (...texts: string[]) =>
  waitFor(() => {
    for (const one of texts) expect(text()).toContain(one);
  });
const controls = () => [...(onScreen()?.querySelectorAll<HTMLElement>("button, a") ?? [])];
const named = (element: HTMLElement) =>
  plain(element.getAttribute("aria-label") ?? element.innerHTML.replace(/<[^>]*>|&nbsp;/g, " ")).trim();
const click = (name: string) =>
  act(async () => {
    const found = controls().filter((element) => named(element) === name && !element.hasAttribute("disabled"));
    const [button] = found.toReversed(); // that of a dialog comes last
    if (!button) throw new Error(`No « ${name} » in ${text()}`);
    button.click();
  });
const go = (...addresses: string[]) => act(async () => restart("/", ...addresses));
const address = () => places.get().at(-1)?.address;
const row = (id: Brand, more: Partial<BrandReading> = {}) =>
  data.write(
    save(brandReadings, {
      id,
      cursor: null,
      readAt: "2026-12-16T07:00:00.000Z",
      missedFrom: null,
      missedTo: null,
      ...more,
    }),
  );

const empty: Record<string, unknown> = {
  "/v3/users/sleep": { nights: [] },
  "/v3/users/nightly-recharge": { recharges: [] },
  "/v3/exercises": [],
  "/measure": { status: 0, body: { updatetime: 1, measuregrps: [], more: 0, offset: 0, timezone: "Europe/Paris" } },
};
const answersEmpty = (path: string) => ({ status: 200, body: JSON.stringify(empty[path]) });
const night = {
  date: "2026-12-24",
  sleep_start_time: "2026-12-23T23:00:00+01:00",
  sleep_end_time: "2026-12-24T07:00:00+01:00",
};

followLinks();
followConnections();
followAccount();

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.setSystemTime(new Date("2026-12-24T08:15:00+01:00"));
  data = new Database(await openFile(nodeSqlite()));
  await data.write(save(athletes, newAthlete()));
  storage.data = Promise.resolve(data);
  window.scrollTo = () => {};
  Object.assign(phone, {
    connect: async () => ({ result: "connected" }),
    withdrawal: "done",
    fails: false,
    answer: answersEmpty,
  });
  Object.assign(homelab, { name: "athlete@exemple.fr", signIn: { result: "signed-in" } });
  readings.forget();
  forgetPutOff();
  logbook.set(true);
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => {
    becomes({ polar: "none", withings: "none" });
    tell("account", signedIn());
    root.render(<App />);
  });
});
afterEach(async () => {
  vi.useRealTimers();
  await act(async () => {
    root.unmount();
    restart("/");
  });
});

it("1 to 2d: from Profil to the first reading, and back from there to Profil", async () => {
  await go("/profile");
  await shows("Aucune appli connectée.");
  await click("Connecter une appli ou un appareil");
  await shows("Connecte une appli ou un appareil pour que tes mesures arrivent sur ce téléphone.");
  // The phone has not said yet whether Peppy is connected (peppy.test.tsx).
  const tiles = () => [...(onScreen()?.querySelectorAll(".app-tile h3") ?? [])].map((tile) => tile.textContent);
  expect(tiles()).toEqual(["Polar", "Withings", "Garmin Connect", "Google Fit", "Peppy", "Samsung Health", "Strava"]);
  await click("Polar");
  await shows("Connecter Polar", "tes nuits : sommeil", "Polar ne donne pas ceux d’avant.");

  let come = (_: { result: ConnectResult }) => {};
  phone.connect = () => new Promise((done) => (come = done));
  await click("Continuer vers Polar");
  await shows("Connexion à Polar", "Un instant…");
  empty["/v3/users/sleep"] = { nights: [night] };
  await act(async () => come({ result: "connected" }));
  await shows("Polar est connecté", "1 nuit reçue. Tes entraînements arriveront à partir de maintenant.");
  await shows("Dernière synchro aujourd’hui à 08:15");
  empty["/v3/users/sleep"] = { nights: [] };
  expect(places.get().map((place) => place.address)).toEqual(["/", "/profile", "/profile/apps/polar"]);

  await go("/profile");
  await shows("Synchro à 08:15");
  await go("/profile", "/profile/apps");
  expect(tiles().at(-1)).toBe("Polar"); // the connected ones come last
  await go("/profile", "/profile/apps/polar");
  await shows("Dernière synchro");
  expect(text()).not.toContain("Polar est connecté"); // it was read
});

it("3 to 3c, 9b: each way back that connects nothing says so on the screen that was left", async () => {
  await go("/profile/apps/withings/connect");
  for (const [end, said] of [
    [{ problem: "offline" }, "Il en faut pour connecter Withings. Rien n’a changé."],
    [{ result: "denied" }, "Withings n’est pas connecté"],
    [{ result: "left" }, "Tu as quitté la page de Withings avant la fin."],
    [{ problem: "unavailable" }, "Withings n’a pas pu être connecté"],
  ] as const) {
    phone.connect = () => ("problem" in end ? refused(end.problem) : Promise.resolve(end));
    await click("Continuer vers Withings");
    await shows(said, "Toutes tes pesées passées.");
  }
  phone.connect = () => refused("not-member");
  await click("Continuer vers Withings");
  await shows("Le compte athlete@exemple.fr ne fait pas partie du groupe.");
  await click("Retour");
  await shows("Connecter Withings");
  expect(address()).toBe("/profile/apps/withings/connect");
});

it("9 to 9c: signs in to Chalker first", async () => {
  await act(async () => {
    homelab.name = undefined;
    tell("account", {});
  });
  await go("/profile/apps/polar/connect");
  await shows("Connecte-toi d’abord à Chalker");
  // What Chalker does with the data can be read before the sign-in.
  const read = [...document.querySelectorAll("a")].find((a) => a.textContent === "Ce que Chalker fait de tes données");
  expect(read?.getAttribute("href")).toBe("https://chalker.hoareau-marion.eu/privacy");
  homelab.signIn = { result: "left" };
  await click("Me connecter");
  await shows("Tu as quitté la page de connexion.");
  homelab.signIn = { result: "refused" };
  await click("Me connecter");
  await shows("Le compte autre@exemple.fr ne fait pas partie du groupe.");
  homelab.signIn = { result: "signed-in" };
  await click("Utiliser un autre compte");
  await shows("Tu peux continuer", "Il reste l’accord de Polar.");
  await click("Continuer vers Polar");
  await shows("Polar est connecté");
});

it("3d, 4b: a first reading that is cut keeps what came; without a network, a press says it", async () => {
  phone.answer = () => ({ problem: "offline" });
  await go("/profile/apps/withings/connect");
  await click("Continuer vers Withings");
  await shows("La première synchro s’est arrêtée", "dès qu’il y a du réseau", "Première synchro pas finie");
  phone.answer = answersEmpty;
  await click("Synchroniser maintenant");
  await shows("Withings est connecté", "Les prochaines arriveront toutes seules.");

  phone.answer = () => ({ problem: "offline" });
  await click("Synchroniser maintenant");
  await shows("Pas de réseau", "Rien n’est perdu. Chalker réessaiera tout seul.");
});

it("5: a lost connection is said on Accueil until « Plus tard », in Profil and on its page", async () => {
  await row("polar");
  await act(async () => becomes({ polar: "lost" }));
  const said =
    "Rien n’arrive depuis le 16 déc. 2026. Reconnecte Polar avant le 13 janv. 2027 pour ne pas perdre de nuits.";
  await shows("Polar : connexion perdue", said);
  await click("Plus tard");
  expect(text()).not.toContain("connexion perdue");
  await go("/profile");
  await shows("Connexion perdue");
  await click("Polar Connexion perdue");
  await shows(said);
  await click("Reconnecter Polar");
  await shows("Ce qui manque depuis la dernière synchro.");
  empty["/v3/users/sleep"] = { nights: [night] };
  await click("Continuer vers Polar");
  await shows("Polar est reconnecté", "1 nuit reçue. Rien n’est en double.");
  empty["/v3/users/sleep"] = { nights: [] };

  await row("withings");
  await act(async () => becomes({ withings: "lost" }));
  await go("/profile/apps/withings");
  await shows("Aucune pesée n’est perdue : elles arriveront quand tu reconnecteras Withings.");
});

it("6: on a new phone, what the backup had connected is to connect again", async () => {
  await row("polar", { readAt: "2026-12-22T07:00:00.000Z" });
  await row("withings", { readAt: "2026-12-22T07:00:00.000Z" });
  await shows("Polar et Withings sont à reconnecter", "Voir dans Profil");
  await go("/profile/apps/polar");
  await shows("À reconnecter sur ce téléphone", "Reconnecte Polar avant le 19 janv. 2027");

  const aside = document.createElement("ul");
  const other = createRoot(aside);
  await act(async () => other.render(<AppsToReconnect />));
  await waitFor(() =>
    expect(plain(aside.textContent)).toContain("Applis connectées. Polar et Withings sont à reconnecter, dans Profil."),
  );
  await act(async () => other.unmount());

  await go("/");
  await act(async () => becomes({ withings: "connected" }));
  await shows("Polar est à reconnecter");
});

it("7b, 7c: says before nights are lost, then which days may be missing until « Compris »", async () => {
  await row("polar", { readAt: "2026-12-03T07:00:00.000Z" });
  phone.answer = () => ({ problem: "offline" });
  await act(async () => becomes({ polar: "connected" }));
  await act(() => readings.all());
  await shows(
    "Des nuits Polar bientôt perdues",
    "Dernière synchro le 3 déc. 2026",
    "Il en faut avant le 31 déc. 2026.",
  );
  phone.answer = answersEmpty;
  await click("Réessayer");
  await waitFor(() => expect(text()).not.toContain("bientôt perdues"));

  await row("polar", { readAt: "2026-12-24T07:00:00.000Z", missedFrom: "2026-11-03", missedTo: "2026-11-27" });
  await go("/profile/apps/polar");
  await shows(
    "Chalker n’a rien reçu pendant 7 semaines, et Polar ne donne que les 4 dernières. Tes nuits et tes entraînements du 3 au 27 nov. 2026 n’ont pas pu arriver.",
  );
  await click("Compris");
  await waitFor(() => expect(text()).not.toContain("Des données peuvent manquer"));
});

it("8: disconnecting says what the brand was told, and what the athlete has to do", async () => {
  await row("polar");
  await row("withings");
  await act(async () => becomes({ polar: "connected", withings: "connected" }));
  await go("/profile");
  await shows("Synchro 16 déc.");
  await click("Déconnecter Polar");
  await shows("Chalker retire aussi son accès chez Polar.");
  phone.fails = true;
  await click("Déconnecter");
  await shows("Polar n’a pas été déconnecté");
  Object.assign(phone, { fails: false, withdrawal: "offline" });
  await click("Déconnecter");
  await shows("Polar est déconnecté", "Sans réseau, Chalker n’a pas pu retirer son accès chez Polar");
  expect(controls().map(named)).not.toContain("Déconnecter Polar");
  expect(await data.find(brandReadings, "polar")).toBeNull();

  phone.withdrawal = "by-hand";
  await go("/profile", "/profile/apps/withings");
  await shows("Connexion");
  await click("Déconnecter Withings");
  await click("Déconnecter");
  await shows("Withings est déconnecté", "va dans ton compte Withings.", "Aucune appli connectée.");
  expect(address()).toBe("/profile");
});

it("9d: a pause asks for the sign-in alone, and the reading follows it", async () => {
  await row("withings");
  await act(async () => becomes({ withings: "paused" }));
  await shows("Withings est en pause", "aucune n’est perdue");
  await go("/profile");
  await shows("En pause : connecte-toi");
  await click("Withings En pause : connecte-toi");
  await click("Me connecter");
  await act(async () => becomes({ withings: "connected" }));
  await shows("Synchroniser maintenant");
});

it("says that conditions are to accept, and that a brand has been silent for long", async () => {
  await row("polar", { readAt: "2026-12-16T07:00:00.000Z" });
  await act(async () => becomes({ polar: "connected" }));
  await go("/profile/apps/polar");
  phone.answer = () => ({ status: 403, body: "" });
  await shows("Synchroniser maintenant");
  await click("Synchroniser maintenant");
  await shows("Polar n’envoie rien. Accepte ses conditions dans ton compte Polar, puis synchronise.");
  phone.answer = () => ({ problem: "unavailable" });
  await click("Synchroniser maintenant");
  await shows("Polar ne répond pas", "Rien n’arrive depuis le 16 déc. 2026.");
  await act(async () => vi.setSystemTime(new Date("2026-12-22T08:00:00+01:00")));
  await go("/profile", "/profile/apps/polar");
  await click("Synchroniser maintenant");
  await shows("Polar ne répond pas", "Rien n’est perdu.");
  await go("/profile", "/profile/apps/polar");
  await shows("Dernière synchro le 16 déc. 2026 à 08:00");
  expect(text()).not.toContain("ne répond pas"); // under a week, the date is enough
});

it("keeps the sensor of the heart rate, for a watch alone", async () => {
  await row("polar");
  await row("withings");
  await act(async () => becomes({ polar: "connected", withings: "connected" }));
  await go("/profile/apps/polar");
  await shows("Capteur cardio de tes séances");
  await act(async () => onScreen()?.querySelectorAll<HTMLElement>("[type=radio]")[1]?.click());
  await click("Enregistrer");
  await shows("Capteur cardio enregistré.");
  expect((await data.athlete()).polarSensor).toBe("chest");
  await go("/profile/apps/withings");
  await shows("Déconnecter Withings");
  expect(text()).not.toContain("Capteur cardio");
});

// Last: from here on the app reads by itself.
it("goes on once Android has given back a page of a brand that it had stopped, and reads at the opening", async () => {
  await act(async () => followReadings());
  await act(async () => tell("ended", { brand: "polar", result: "denied" }));
  expect(address()).toBe("/profile/apps/polar/connect");
  await shows("Tu as refusé l’accès.");
  await act(async () => {
    becomes({ polar: "connected" });
    tell("ended", { brand: "polar", result: "connected" });
  });
  await shows("Polar est connecté");
  expect(address()).toBe("/profile/apps/polar");

  await go("/profile");
  await act(async () => becomes({ withings: "connected" }));
  await shows("Synchro à venir");
  await act(async () => document.dispatchEvent(new Event("visibilitychange")));
  await waitFor(async () => expect(await data.find(brandReadings, "withings")).not.toBeNull());
});
