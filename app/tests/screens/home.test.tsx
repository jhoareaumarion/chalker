import { renderToStaticMarkup } from "react-dom/server";
import { expect, it } from "vitest";
import { HomeForme } from "../../src/screens/home/HomeForme";
import { HomeCompleted, HomeHead } from "../../src/screens/home/HomeHead";
import { HomeProgression } from "../../src/screens/home/HomeProgression";
import { HomeToDo } from "../../src/screens/home/HomeToDo";
import { forme, progression, TODAY, toDo } from "./home-data";

const plain = (text: string) => text.replace(/[\u00a0\u202f]/g, " ");
const words = (html: string) =>
  plain(html)
    .replace(/<svg.*?<\/svg>/g, "")
    .replace(/<[^>]+>/g, "|")
    .replace(/\|+/g, "|");
const names = (html: string) => [...html.matchAll(/aria-label="([^"]*)"/g)].map(([, name = ""]) => plain(name));

it("writes the cards of « À faire », with « Lancer », « RPE » and « Valider »", () => {
  const html = renderToStaticMarkup(<HomeToDo {...toDo} />);
  expect(words(html)).toContain("Prévue aujourd’hui|");
  expect(words(html)).toContain("Back squat, Pull-up, Push-up |+1|");
  expect(words(html)).toContain("Hier · 9t + 12|");
  expect(words(html)).toContain("Prévue dim. 20 déc., à valider|");
  expect(words(html)).toContain("3 PR trouvés|Dans tes anciennes séances, plus lourds que ton PR.|Voir les PR|");
  // The plan of today alone: one of a day gone by is validated.
  expect(html.match(/href="#\/sessions\/[^"]*\/run"/g)).toEqual([`href="#/sessions/${toDo.toDo.shown?.id}/run"`]);
  const [, yesterday, past] = [
    ...(toDo.toDo.shown ? [toDo.toDo.shown] : []),
    ...toDo.toDo.toRate,
    ...toDo.toDo.pastPlans,
  ];
  const links = [...html.matchAll(/href="#\/sessions\/([^"/]+)\/(rpe|edit)"/g)].map(([, id, page]) => [id, page]);
  expect(links).toEqual([
    [yesterday?.id, "rpe"],
    [past?.id, "edit"],
  ]);
  expect(names(html)).toContainEqual(expect.stringMatching(/^Valider /));
});

it("counts only the cards of « À faire » that are there", () => {
  const place = (offers: number) =>
    words(renderToStaticMarkup(<HomeToDo {...toDo} offers={offers} />)).match(/\|(\d+ \/ \d+)\|/)?.[1];
  expect(place(1)).toBe("1 / 4");
  expect(place(0)).toBe("1 / 3");
});

it("says that there is nothing to do", () => {
  const html = renderToStaticMarkup(
    <HomeToDo {...toDo} offers={0} toDo={{ shown: null, toRate: [], pastPlans: [] }} />,
  );
  expect(words(html)).toBe("|À faire|Rien de prévu aujourd’hui.|Nouvelle séance|");
  expect(html).toContain(`class="btn btn-primary" href="#/sessions/choose"`);
});

it("puts a booked class of today before what waits, and a later one after", () => {
  const booking = { id: "7", name: "WOD", startsAt: "18:30:00", endsAt: "19:30:00", notGoing: false };
  const at = (day: string) => {
    const html = renderToStaticMarkup(<HomeToDo {...toDo} next={{ booking: { ...booking, day }, session: null }} />);
    const text = words(html);
    expect(html).toContain(`class="btn" href="#/sessions/choose"`);
    return ["Prévue aujourd’hui", "Réservé dans Peppy", "Hier"].toSorted((a, b) => text.indexOf(a) - text.indexOf(b));
  };
  expect(at(TODAY)).toEqual(["Prévue aujourd’hui", "Réservé dans Peppy", "Hier"]);
  expect(at("2026-12-31")).toEqual(["Prévue aujourd’hui", "Hier", "Réservé dans Peppy"]);
});

it("writes the four tiles of « Forme », two without a watch app", () => {
  const html = renderToStaticMarkup(<HomeForme forme={forme} />);
  expect(words(html)).toContain("|Forme|Polar|Voir le détail|");
  for (const label of ["Séances", "Charge 7 j", "VFC de nuit", "Sommeil", "moy. 7 nuits"])
    expect(plain(html)).toContain(label);
  expect(names(html)).toHaveLength(4);
  // Each tile leads to its section of « Tendances ».
  expect([...html.matchAll(/href="#\/trends\/([a-z]+)"/g)].map(([, section]) => section)).toEqual([
    "charge",
    "nuits",
    "sommeil",
  ]);
  const without = renderToStaticMarkup(
    <HomeForme forme={{ ...forme, watch: false, reading: null, nights: null, providers: [] }} />,
  );
  expect(names(without)).toHaveLength(2);
});

it("keeps a tile without a value in its place, and says why", () => {
  const html = renderToStaticMarkup(
    <HomeForme forme={{ ...forme, reading: null, nights: null, wait: { nights: 6 } as never }} />,
  );
  expect(names(html)).toContain("VFC de nuit : pas de valeur, Zone dans 6 nuits. Voir le détail");
  expect(names(html)).toContain("Sommeil : pas de valeur, Moins de 4 nuits. Voir le détail");
});

it("writes the three tiles of « Progression » as the site", () => {
  const html = renderToStaticMarkup(<HomeProgression {...progression} />);
  expect(names(html)).toContain("Force : Back squat, 1RM de 105 kg, ≈ 110 kg possible, +5 %. Voir le lift");
  expect(words(html)).toContain("105 → ≈ 110 kg |+5 %|");
  expect(words(html)).toContain("+ 2 autres PR à tenter");
  expect(words(html)).toContain("Ischio-jambiers, mollets |+1|");
  expect(words(html)).toContain("Une suggestion, pas une mesure. Sur 9 jours d’historique.");
  expect(words(html)).toContain(`18 / ${progression.skills.total}`);
  expect(names(html)).toContain("Prévoir une séance PR de Back squat");
  expect(html).not.toMatch(/Enregistrer/);
});

it("says what to do without a record, a session or a skill left", () => {
  const html = renderToStaticMarkup(
    <HomeProgression
      force={null}
      skills={{ achieved: 34, total: 34, next: null, best: null }}
      muscles={{ hasSessions: false, historyDays: 0, provisional: false, priority: null, toStrengthen: null }}
    />,
  );
  expect(names(html)).toEqual([
    "Force : aucun PR pour l’instant. Voir les PR",
    "Skills : 34 sur 34 acquis. Voir les skills",
    "Muscles : Enregistre une première séance pour obtenir un bilan. Voir le bilan musculaire",
  ]);
  expect(html).toContain('href="#/prs/new"');
  expect(words(html)).toContain("Enregistrer un max");
});

it("welcomes the athlete, and tells which of their movements are now complete", () => {
  expect(words(renderToStaticMarkup(<HomeHead today={TODAY} name="Sam" />))).toBe(
    "|jeudi 24 décembre 2026|Bienvenue, Sam|",
  );
  const html = renderToStaticMarkup(<HomeCompleted names={["Sled drag"]} onSeen={() => {}} />);
  expect(words(html)).toContain("Ton mouvement « Sled drag » est maintenant complet");
  expect(renderToStaticMarkup(<HomeCompleted names={[]} onSeen={() => {}} />)).toBe("");
});
