// @vitest-environment happy-dom
import { act } from "react";
import { beforeAll, expect, it, vi } from "vitest";
import { back, followLinks, open, places } from "../../src/navigation";
import type { Booking } from "../../src/rules/bookings";
import type { Session } from "../../src/rules/session";
import { RENFO_ENTRY } from "../../src/screens/entry/openEntry";
import { remove, save } from "../../src/storage/database";
import { bookings, sessions } from "../../src/storage/tables";
import {
  all,
  aNewPhone,
  data,
  draft,
  eyebrow,
  field,
  kill,
  next,
  onlySession,
  page,
  pick,
  press,
  shows,
  textOf,
  texts,
  title,
} from "./entry-pages";

// Preparing a class booked in Peppy (ADR 0072, sections 4 and 5): sections 3 to 5 of cours-peppy.html, whose numbers are
// in the names. It is Thursday 24 December 2026, 18:30.

vi.mock("../../src/storage/storage", () => import("./entry-storage"));
aNewPhone();
beforeAll(followLinks);

const openGym: Booking = {
  id: "7",
  name: "Open Gym - Mezzanine",
  day: "2026-12-31",
  startsAt: "08:30:00",
  endsAt: "10:00:00",
  notGoing: false,
};
/** It has begun. */
const wod: Booking = { ...openGym, id: "8", name: "WOD", day: "2026-12-24", startsAt: "18:00:00", endsAt: "19:00:00" };
const GYM = "Open Gym - Mezzanine · jeu. 31 déc. à 8:30";

const booked = (...all: Booking[]) => act(() => data.write(...all.map((one) => save(bookings, one))));
const says = (...expected: string[]) =>
  act(() =>
    vi.waitFor(() => {
      for (const one of expected) expect(textOf(page())).toContain(one);
    }, 4_000),
  );
const isGone = (gone: string) => act(() => vi.waitFor(() => expect(textOf(page())).not.toContain(gone), 4_000));
const row = (name: string) => texts(".list .row").find((each) => each.startsWith(name));

/** « Renfo libre » of one movement, from « Quel type de séance ? ». */
async function aRenfo() {
  await shows("Quel type de séance ?");
  await pick("Renfo libre");
  await shows("Que fais-tu ?");
  await press("Ajouter un mouvement");
  await act(() => vi.waitFor(() => expect(texts("a.pick .pick-name")).toContain("Push-up")));
  await pick("Push-up");
  await shows("Push-up");
  await next("OK");
  await shows("Quels mouvements ?");
  await press("Continuer");
  await shows("Que fais-tu ?");
}

async function prepared(): Promise<Session> {
  await booked(openGym);
  await says("Open Gym - Mezzanine");
  await press("Préparer Open Gym - Mezzanine");
  await aRenfo();
  await press("Continuer");
  await shows("Ta séance");
  await press("Planifier");
  return (await onlySession()).session;
}

it("4b and 4e: « Préparer » opens the pages of « Nouvelle séance », and none asks for the date", async () => {
  await booked(openGym);
  await says("Open Gym - Mezzanine");
  await press("Préparer Open Gym - Mezzanine");
  await shows("Quel type de séance ?");
  expect(eyebrow()).toBe(GYM);
  await aRenfo();
  expect(eyebrow()).toBe(GYM);
  await press("Continuer");
  // Right to the summary, which says it and can change it.
  await shows("Ta séance");
  expect(eyebrow()).toBe(GYM);
  expect(row("Date")).toBe("DateJeu. 31 déc. 2026, 08:30, du cours réservé");
  await act(async () => all(".list .row")[0]?.click());
  await shows("Quelle date ?");
  expect(field("Date").value).toContain("2026-12-31");
  await act(async () => back());
  await shows("Ta séance");
  await act(async () => back());
  await shows("Que fais-tu ?");
  await press("Continuer");
  await press("Planifier");
  expect((await onlySession()).session).toMatchObject({
    isPlanned: true,
    performedOn: "2026-12-31",
    performedAt: "08:30:00",
  });
});

it("4a: an Open Gym offers what Chalker prepares first, and its session keeps where it is", async () => {
  await booked(openGym);
  await says("Chalker peut te proposer un renfo.");
  await press("Préparer Open Gym - Mezzanine");
  await shows("Quel type de séance ?");
  expect(texts("h2")).toEqual(["Séance proposée", "Ta séance"]);
  await aRenfo();
  await press("Continuer");
  await press("Planifier");
  const { session } = await onlySession();
  expect(session.areaKey).toBe("mvp-mezzanine");
  await says("CrossFit MVP · Mezzanine");
});

it("another class keeps the order, offers nothing and says nothing of the bar", async () => {
  await booked({ ...openGym, name: "WOD" });
  await says("WOD");
  expect(textOf(page())).not.toContain("proposer un renfo");
  await press("Préparer WOD");
  await shows("Quel type de séance ?");
  expect(texts("h2")).toEqual(["Ta séance", "Séance proposée"]);
  await pick("PR");
  await shows("Quels lifts ?");
  expect(textOf(page())).not.toContain("on ne lâche pas la barre");
  await act(async () => back());
  await aRenfo();
  await press("Continuer");
  await press("Planifier");
  expect((await onlySession()).session.areaKey).toBeNull();
});

it("4d and 5d: upstairs, the lifts and the start of the run say not to drop the bar, and refuse no lift", async () => {
  await booked(openGym);
  await says("Open Gym - Mezzanine");
  await press("Préparer Open Gym - Mezzanine");
  for (const kind of ["Renfo Haltéro", "PR"]) {
    await shows("Quel type de séance ?");
    await pick(kind);
    await says("Mezzanine : on ne lâche pas la barre.", "Clean");
    expect(eyebrow()).toBe(GYM);
    await act(async () => back());
  }
  await aRenfo();
  await press("Continuer");
  await press("Planifier");
  const { session } = await onlySession();
  vi.setSystemTime(new Date("2026-12-31T08:20:00"));
  await kill();
  await act(async () => open(`/sessions/${session.id}/run`));
  await shows("Ton ressenti");
  await press("Passer");
  await says("Mezzanine : on ne lâche pas la barre.");
});

it("4c: the area of a Renfo Skill comes from the name of the class", async () => {
  for (const [name, area] of [
    ["OPEN GYM MEZZANINE", "CrossFit MVP · Mezzanine"],
    ["Open Gym", "CrossFit MVP · Floor"],
  ] as const) {
    await booked({ ...openGym, name });
    await says(name);
    await press(`Préparer ${name}`);
    await shows("Quel type de séance ?");
    await pick("Renfo Skill");
    await act(() => vi.waitFor(() => expect(all("label.pick, .pick input").length).toBeGreaterThan(0), 4_000));
    await act(async () => page().querySelector<HTMLElement>(".pick input")?.click());
    await act(async () => all("button[type=submit]").at(-1)?.click());
    await says(area);
    expect(field(area).checked, name).toBe(true);
    await act(async () => open("/"));
  }
});

it("5a to 5c: the class and its plan are one, on Accueil, in Séances and on its page", async () => {
  const { id } = await prepared();
  // Its page names the class.
  await says("Open Gym - Mezzanine", "Réservé dans Peppy · 8:30 – 10:00", "Je n'y vais plus");
  await act(async () => open("/"));
  await says("Jeu. 31 déc. · 8:30 – 10:00", "Open Gym - Mezzanine · Réservé dans Peppy", "Push-up");
  expect(all(".todo-card")).toHaveLength(1);
  expect(all(`.todo-card a[href="#/sessions/${id}"]`)).toHaveLength(1);
  expect(textOf(page())).not.toContain("Préparer");
  // To come: nothing to validate.
  expect(all(".todo-card .todo-action")).toHaveLength(0);
  await act(async () => open("/sessions"));
  await says("Planifiée");
  expect(textOf(page())).not.toContain("Réservé");

  // Deleted, it leaves the class.
  await act(async () => open(`/sessions/${id}/delete`));
  await shows("Supprimer cette séance ?");
  await press("Supprimer");
  await says("Réservé");
  expect(await data.all(bookings)).toEqual([openGym]);
});

it("5b: the day itself, its card has « Lancer »", async () => {
  const { id } = await prepared();
  await act(async () => open("/"));
  vi.setSystemTime(new Date("2026-12-31T08:00:00"));
  await kill();
  await says("Aujourd'hui · 8:30 – 10:00", "Open Gym - Mezzanine · Réservé dans Peppy");
  expect(all(`a[href="#/sessions/${id}/run"]`)).toHaveLength(1);
  expect(all(".todo-card")).toHaveLength(1);
});

it("5f: a class that has begun is logged, with its day and its time, and is done", async () => {
  await booked(wod);
  await says("WOD", "Aujourd'hui · 18:00 – 19:00");
  await press("Saisir WOD");
  await aRenfo();
  await press("Continuer");
  // Nothing to score in a Renfo, and the date is known: the RPE.
  expect(title()).toBe("Comment était ta séance, dans son ensemble ?");
  await press("Passer");
  await shows("Ta séance");
  await press("Enregistrer la séance");
  expect((await onlySession()).session).toMatchObject({
    isPlanned: false,
    performedOn: "2026-12-24",
    performedAt: "18:00:00",
  });
  // Done, its class is in nobody's way: no question on its page, one card on Accueil.
  expect(textOf(page())).not.toContain("Je n'y vais plus");
  await act(async () => open("/"));
  await says("Faite aujourd'hui");
  expect(all(".todo-card")).toHaveLength(1);
});

it("3b: « Je n'y vais plus » on a prepared class asks what becomes of the plan", async () => {
  const session = await prepared();
  await press("Je n'y vais plus, Open Gym - Mezzanine");
  await says(
    "Tu n'y vas plus ?",
    "Tu avais préparé un renfo pour ce cours.",
    "Pense à annuler aussi le cours dans Peppy.",
  );
  await press("Annuler");
  expect(await data.all(bookings)).toEqual([openGym]);

  // Kept, it is a plan like another.
  await press("Je n'y vais plus, Open Gym - Mezzanine");
  await press("Garder le renfo");
  await says("Cours retiré");
  expect(await data.all(sessions)).toEqual([session]);
  expect(textOf(page())).not.toContain("Réservé dans Peppy");
  await press("Remettre le cours");
  await says("Réservé dans Peppy");

  await press("Je n'y vais plus, Open Gym - Mezzanine");
  await press("Supprimer le renfo");
  await act(() => vi.waitFor(async () => expect(await data.all(sessions)).toEqual([]), 4_000));
  await says("Séances", "Cours retiré");
  expect(places.get().map(({ address }) => address)).toEqual(["/", "/sessions"]);
  expect(await data.all(bookings)).toEqual([{ ...openGym, notGoing: true }]);
});

it("a plan stays when the calendar no longer has its class", async () => {
  await prepared();
  await act(() => data.write(remove(bookings, openGym.id)));
  await isGone("Réservé dans Peppy");
  expect(await data.all(sessions)).toHaveLength(1);
});

it("a class that is left is not that of the next session, and its draft is taken up for itself alone", async () => {
  await booked(openGym);
  await says("Open Gym - Mezzanine");
  await press("Préparer Open Gym - Mezzanine");
  await aRenfo();
  await act(() =>
    vi.waitFor(async () => expect(await draft()).toMatchObject({ booked: { name: openGym.name } }), 4_000),
  );
  await kill();

  // A session of one's own: the draft of the class waits.
  await act(async () => open("/sessions/choose"));
  await shows("Quel type de séance ?");
  expect(eyebrow()).toBe("Nouvelle séance");
  await act(async () => open(RENFO_ENTRY));
  await says("La reprendre");
  await act(async () => open("/"));

  await says("Open Gym - Mezzanine");
  await press("Préparer Open Gym - Mezzanine");
  await shows("Quel type de séance ?");
  await pick("Renfo libre");
  await shows("Que fais-tu ?");
  expect([eyebrow(), textOf(page()).includes("Push-up")]).toEqual([GYM, true]);
});
