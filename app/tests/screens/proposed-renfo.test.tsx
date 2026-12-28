// @vitest-environment happy-dom
import { act } from "react";
import { expect, it, vi } from "vitest";
import { back, followLinks, open, places } from "../../src/navigation";
import type { Session } from "../../src/rules/session";
import { save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { achievements, sessions } from "../../src/storage/tables";
import {
  all,
  aNewPhone,
  close,
  data,
  draft,
  draw,
  error,
  eyebrow,
  field,
  link,
  next,
  page,
  press,
  shows,
  textOf,
  texts,
  tick,
  type,
} from "./entry-pages";

// The Renfo proposed for skills: PlanRenfoTests.cs. It is 24 December 2026, 18:30, and the athlete has no history.

vi.mock("../../src/storage/storage", () => import("./entry-storage"));
aNewPhone();
followLinks();

const says = (expected: string) => act(() => vi.waitFor(() => expect(textOf(page())).toContain(expected), 4_000));
const addresses = () => places.get().map(({ address }) => address);
const choose = async () => {
  await act(async () => open("/skills/renfo"));
  await shows("Que veux-tu améliorer ?");
};
const propose = async (skill = "Ring row", area?: string) => {
  await choose();
  await tick("Tirage");
  await press("Choisir les skills");
  await shows("Quels skills ?");
  await tick(skill);
  if (area) await tick(area);
  await press("Proposer un renfo");
};
const cards = () => texts(".session-head, .part-kind");
/** The page of the first part that is not the warm-up. */
const openPart = async () => {
  const drawn = all("ol.stack-sm > li").find((card) => !textOf(card).includes("échauffement"));
  await act(async () => drawn?.querySelector("a")?.click());
  await act(() => vi.waitFor(() => expect(all(".die").length).toBeGreaterThan(0), 4_000));
};
const lines = () => texts(".mv-item .row-title");
const die = (at: number) => all(".die")[at] as HTMLButtonElement;
const roll = (at: number) => act(async () => die(at).click());
const only = async () => {
  const [session, ...others] = await data.all(sessions);
  expect(others).toEqual([]);
  return session as Session;
};

it("asks for the skillsets, then for the skills and the place, and says what is missing", async () => {
  await choose();
  expect(eyebrow()).toBe("Étape 1 sur 3");
  await press("Choisir les skills");
  expect(error()).toEqual(["Choisis 1 ou 2 skillsets."]);
  await tick("Tirage");
  await tick("Gainage");
  // Two at most: the others wait for one to be unticked.
  expect(all("input").filter((input) => !(input as HTMLInputElement).disabled)).toHaveLength(2);
  await press("Choisir les skills");
  await shows("Quels skills ?");
  expect(eyebrow()).toBe("Étape 2 sur 3");
  expect(error()).toEqual([]);
  expect(texts(".seg label")).toEqual(["Chez moi", "CrossFit MVP · Floor", "CrossFit MVP · Mezzanine"]);
  expect((field("CrossFit MVP · Floor") as HTMLInputElement).checked).toBe(true);
  await tick("Ring row");
  await press("Proposer un renfo");
  expect(error()).toEqual(["Choisis 1 ou 2 skills dans chaque skillset."]);
  // The arrow of the phone goes to the first step, with its choices.
  await act(async () => back());
  await shows("Que veux-tu améliorer ?");
  expect((field("Tirage") as HTMLInputElement).checked).toBe(true);
});

it("says how many skills are started, and where the athlete stands on each", async () => {
  await data.write(
    save(achievements, {
      id: newId(),
      skillKey: "ring-row",
      level: 1,
      achievedOn: "2026-12-01",
      note: null,
      createdAt: "2026-12-01T10:00:00.000Z",
      updatedAt: "2026-12-01T10:00:00.000Z",
    }),
  );
  await choose();
  expect(textOf(page())).toContain("0 sur 13 acquis, 1 en cours");
  await tick("Tirage");
  await press("Choisir les skills");
  await shows("Quels skills ?");
  expect(textOf(field("Ring row").closest("label"))).toMatch(/1\/\d+$/);
});

it("proposes a Renfo that is planned for today, with its skills and its place", async () => {
  await propose();
  await shows("Ta séance");
  expect(eyebrow()).toBe("Renfo Skill · suggestion");
  expect(textOf(page())).toMatch(/≈ \d+ min, dont \d+ min d'échauffement · \d+ mouvements/);
  expect(textOf(page())).toContain("C'est une suggestion");
  expect(textOf(page())).not.toContain("score");
  expect(texts(".list .row-title")).toEqual(["Date", "Lieu", "Type de travail"]);
  expect(textOf(page())).toContain("CrossFit MVP · Floor");
  expect(textOf(page())).toContain("Ring row : ");
  // Only looked at, it leaves no draft.
  expect(await draft()).toBeNull();

  await press("Planifier");
  await says("Planifiée");
  const plan = await only();
  expect([plan.isPlanned, plan.performedOn, plan.areaKey, plan.rpe]).toEqual([true, "2026-12-24", "mvp-floor", null]);
  expect(plan.parts.some(({ isWarmup }) => isWarmup)).toBe(true);
  expect(addresses()).toEqual(["/", `/sessions/${plan.id}`]);
});

it("stays a plan when its time comes while it is adjusted", async () => {
  await propose();
  await shows("Ta séance");
  vi.setSystemTime(new Date("2026-12-24T19:45:00"));
  await press("Planifier");
  await says("Planifiée");
  expect((await only()).isPlanned).toBe(true);
});

it("a day gone is refused, today is not", async () => {
  await propose();
  await shows("Ta séance");
  await link("Date");
  await type("Date", "2026-12-23T18:30");
  await next("OK");
  expect(error()).toHaveLength(1);
  await type("Date", "2026-12-24T07:00");
  await next("OK");
  await shows("Ta séance");
  await press("Planifier");
  await says("Planifiée");
});

it("the die gives another movement, the focus stays on it, and the card says it was changed", async () => {
  await propose();
  await shows("Ta séance");
  expect(textOf(page())).not.toContain("modifié");
  await openPart();
  const before = lines();
  die(0).focus();
  await roll(0);
  const after = lines();
  expect(after[0]).not.toBe(before[0]);
  expect(after.slice(1)).toEqual(before.slice(1));
  expect(document.activeElement).toBe(die(0));
  expect(die(0).classList.contains("die-rolled")).toBe(true);
  // One that was taken off comes back only once every other was drawn.
  const seen = [before[0], after[0]];
  for (let i = 0; i < 3; i++) {
    await roll(0);
    seen.push(lines()[0]);
  }
  expect(new Set(seen).size).toBe(5);
  await next("OK");
  await shows("Ta séance");
  expect(textOf(page())).toContain("modifié");
});

it("a movement is chosen in the catalogue, or named", async () => {
  await propose();
  await shows("Ta séance");
  await openPart();
  const change = async () => {
    const [button] = all(".line-menu-pop button").filter((b) => textOf(b).startsWith("Changer"));
    await act(async () => button?.click());
    await act(() => vi.waitFor(() => expect(all("input[type=search]")).toHaveLength(1), 4_000));
  };
  await change();
  const search = all("input[type=search]")[0] as HTMLInputElement;
  const own = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value");
  await act(async () => {
    own?.set?.call(search, "Pendlay row");
    search.dispatchEvent(new Event("input", { bubbles: true }));
  });
  await act(async () =>
    all("a.pick")
      .find((a) => textOf(a).startsWith("Pendlay row"))
      ?.click(),
  );
  await act(() => vi.waitFor(() => expect(lines()[0]).toBe("Pendlay row"), 4_000));
  await next("OK");
  await shows("Ta séance");
  expect(textOf(page())).toContain("Pendlay row");
});

it("the same draw is there after the app is killed, and « Effacer » gives the proposal back", async () => {
  await propose();
  await shows("Ta séance");
  await openPart();
  const [first] = lines();
  await roll(0);
  const [drawn] = lines();
  await act(() => vi.waitFor(async () => expect(await draft()).not.toBeNull(), 4_000));
  const address = addresses().at(-1) as string;
  await close();
  await draw();
  await act(async () => open(address));
  await says("Saisie reprise");
  await act(() => vi.waitFor(() => expect(textOf(page())).toContain(drawn), 4_000));
  await press("Effacer");
  await act(() => vi.waitFor(() => expect(textOf(page())).toContain(first), 4_000));
});

it("what was drawn yesterday is not taken up", async () => {
  await propose();
  await shows("Ta séance");
  await openPart();
  await roll(0);
  await act(() => vi.waitFor(async () => expect(await draft()).not.toBeNull(), 4_000));
  const address = addresses().at(-1) as string;
  await close();
  vi.setSystemTime(new Date("2026-12-25T09:00:00"));
  await draw();
  await act(async () => open(address));
  await shows("Ta séance");
  expect(textOf(page())).not.toContain("Saisie reprise");
  expect(textOf(page())).not.toContain("modifié");
  // The new one is kept in its place.
  await openPart();
  await roll(0);
  await act(() => vi.waitFor(async () => expect((await draft()).proposal.day).toBe("2026-12-25"), 4_000));
});

it("the type of work is changed, and makes another proposal", async () => {
  await propose();
  await shows("Ta séance");
  await link("Type de travail");
  await shows("Type de travail");
  expect(texts("fieldset .pick-name")).toContain("Force");
  expect(textOf(page())).toMatch(/Proposé : \S+\. /);
  await link("Retour sans changer");
  await shows("Ta séance");
  await link("Type de travail");
  await shows("Type de travail");
  const other = all("fieldset input").find(
    (input) => !(input as HTMLInputElement).checked && !(input as HTMLInputElement).disabled,
  );
  const name = textOf(other?.closest("label")?.querySelector(".pick-name"));
  await act(async () => other?.click());
  await press("Refaire la proposition");
  await shows("Ta séance");
  expect(textOf(page())).toContain(`Ring row : ${name}`);
  expect(addresses()).toHaveLength(3);
});

it("changing the place loses what was changed: it is asked for, then the choices are there", async () => {
  await propose();
  await shows("Ta séance");
  await openPart();
  await roll(0);
  await next("OK");
  await shows("Ta séance");
  await link("Lieu");
  expect(document.querySelector("dialog[open]")).not.toBeNull();
  const ok = [...document.querySelectorAll<HTMLElement>("dialog[open] button")].find((b) => textOf(b) === "OK");
  await act(async () => ok?.click());
  await shows("Quels skills ?");
  expect((field("Ring row") as HTMLInputElement).checked).toBe(true);
  await act(() => vi.waitFor(async () => expect(await draft()).toBeNull(), 4_000));
});

it("says that nothing can be done in a place, and leads to the choices", async () => {
  await act(async () => open("/sessions/plan/skills/rope-foot-lock/home/auto"));
  await says("Rien de ce qu'il faut pour ces skills ne peut se faire ici.");
  await press("Changer le lieu ou les skills");
  await shows("Que veux-tu améliorer ?");
  expect(await data.all(sessions)).toEqual([]);
});

it("an address that asks for a skill that is gone says so", async () => {
  await act(async () => open("/sessions/plan/skills/gone/mvp-floor/auto"));
  await says("Rien de ce qu'il faut");
});

it("is offered on the Skills page and among the kinds of sessions", async () => {
  await act(async () => open("/skills"));
  await act(() => vi.waitFor(() => expect(textOf(page())).toContain("Prévoir un renfo"), 4_000));
  await link("Prévoir un renfo");
  await shows("Que veux-tu améliorer ?");
  await act(async () => open("/sessions/choose"));
  await shows("Quel type de séance ?");
  expect(cards()).toEqual([]);
  expect(texts(".pick-name")).toContain("Renfo Skill");
});

it("says why a movement has its reps and its load, until the athlete changes them", async () => {
  await propose();
  await shows("Ta séance");
  expect(textOf(page())).not.toContain("la dernière fois");
  await press("Planifier");
  await says("Planifiée");
  // Done as it was planned, a few days before.
  const plan = await only();
  const plannedSets = plan.parts
    .filter((part) => part.type === "accessory" && !part.isWarmup)
    .flatMap((part) =>
      Array.from({ length: part.times }, () => part.movements)
        .flat()
        .filter((set) => set.reps !== null),
    )
    .map((set, position) => ({
      id: newId(),
      position,
      movementId: set.movementId,
      reps: set.reps,
      loadKg: set.quantities[0]?.value ?? null,
      pair: false,
      seconds: null,
      heldSeconds: null,
      isWarmup: false,
    }));
  await data.write(save(sessions, { ...plan, isPlanned: false, performedOn: "2026-12-21", plannedSets }));
  while (places.get().length > 1) await act(async () => back());

  await propose();
  await shows("Ta séance");
  const whys = () => texts("p.muted.small").filter((text) => text.includes("la dernière fois"));
  const before = whys();
  expect(before.length).toBeGreaterThan(1);
  expect(before.every((why) => /^[A-Z].* \+1 rep : tout réussi la dernière fois$/.test(why))).toBe(true);

  // Another movement comes without a last time; the others keep theirs.
  await openPart();
  await roll(0);
  await next("OK");
  await shows("Ta séance");
  expect(whys()).toEqual(before.slice(1));
});
