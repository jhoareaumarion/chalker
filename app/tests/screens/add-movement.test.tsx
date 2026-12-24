// @vitest-environment happy-dom
import { act } from "react";
import { expect, it, vi } from "vitest";
import { back, open } from "../../src/navigation";
import { save } from "../../src/storage/database";
import { ATHLETE_ID, movements } from "../../src/storage/tables";
import { all, aNewPhone, data, page, pick, press, shows, start, textOf, texts, type } from "./entry-pages";

// A movement that the catalogue lacks: « Il manque un lift ? » of « Lifts », and the choice of a movement in the entry.

vi.mock("../../src/storage/storage", () => import("./entry-storage"));
aNewPhone();

const says = (text: string) => act(() => vi.waitFor(() => expect(textOf(page())).toContain(text), 4_000));
const links = () => all("a.btn").map(textOf);
const named = (nameKey: string) => data.all(movements, "name_key = ?", nameKey);

async function addLift(name: string) {
  await type("Nom du lift", name);
  await press("Ajouter au catalogue");
}

it("a lift is added from « Lifts », unless a movement has that name", async () => {
  await data.write(
    save(movements, {
      id: "00000000-0000-4000-8000-000000000001",
      name: "Sandbag carry",
      nameKey: "sandbag carry",
      isLift: false,
      createdByAthleteId: ATHLETE_ID,
      createdAt: "2026-12-01T08:00:00.000Z",
      completedAt: null,
      completionNotifiedAt: null,
      completionSeenAt: null,
    }),
  );
  await act(async () => open("/lifts"));
  await shows("Haltéro");

  // Added in a session, then one of the catalogue: neither is a lift, neither becomes one.
  for (const name of ["Sandbag carry", "Burpee"]) {
    await addLift(name.toLowerCase());
    await says(`« ${name} » existe déjà dans le catalogue.`);
    expect(links()).toEqual([]);
    expect((await named(name.toLowerCase())).map(({ isLift }) => isLift)).toEqual([false]);
  }

  // By its French name: the way to its page.
  await addLift("squat arrière");
  await says("« Back squat » existe déjà dans le catalogue.");
  expect(links()).toEqual(["Ouvrir Back squat"]);

  // A filter that finds nothing is the name to add.
  await type("Filtrer par nom", "Zercher squat");
  await type("Nom du lift", "Zercher squat");
  await press("Ajouter au catalogue");
  await shows("Zercher squat");
  await says("Zercher squat a été ajouté à ton catalogue, sur ce téléphone.");
  expect(await named("zercher squat")).toMatchObject([{ isLift: true, createdByAthleteId: ATHLETE_ID }]);

  await act(async () => back());
  await says("Zercher squat");
  const [added] = await named("zercher squat");
  await act(async () => open(`/lifts/${added?.id}`));
  await shows("Zercher squat");
  expect(textOf(page())).not.toContain("a été ajouté");
});

it("another spelling shows the movement, rather than adding it", async () => {
  await start();
  await pick("AMRAP");
  await shows("Quelle durée ?");
  await press("Continuer");
  await shows("Quels mouvements ?");

  await type("Rechercher un mouvement", "Thrusters");
  await vi.waitFor(() => expect(texts("a.pick .pick-name")).toEqual(["Thruster"]));
  expect(textOf(page())).not.toContain("Ajouter «");

  await type("Rechercher un mouvement", "Tyre flip");
  await says("Ajouter « Tyre flip » au catalogue");
  await says("Il restera sur ce téléphone.");
});
