import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { type ChangelogSource, changelogSource } from "../../src/changelog/source";
import { Changelog } from "../../src/screens/changelog/changelog.page";

const entry = (version: string, area: string, text: string, date = "2026-12-24") => ({ version, date, area, text });

const drawn = (source: ChangelogSource) => renderToStaticMarkup(<Changelog source={source} />);
const headings = (html: string) => [...html.matchAll(/<h([1-4])[^>]*>(.*?)<\/h\1>/g)].map(([, at, text]) => [at, text]);
const summaries = (html: string) =>
  [...html.matchAll(/<summary[^>]*>(.*?)<\/summary>/g)].map(([, text]) => text?.replace(/<[^>]+>/g, "|"));

describe("« Nouveautés »", () => {
  const site = {
    entries: [entry("0.130.2", "Séances", "Tirage au dé"), entry("0.50.0", "Profil", "Ancienne", "2026-12-13")],
    minors: [{ version: "0.131.0", date: "2026-12-16", title: "Renfo pour un PR" }],
  };

  it("shows the versions of the app, the newest open, then the history of the site", () => {
    const versions = [
      entry("0.1.1", "Skills, Accueil", "Renfo depuis l'accueil"),
      entry("0.1.0", "Séances", "Saisie d'un WOD libre"),
      entry("0.1.0", "Haltéro", "Records"),
    ];

    const html = drawn({ installed: "0.1.2", versions, site });

    expect(html).toContain("Version installée : 0.1.2");
    expect(headings(html).filter(([at]) => at === "2")).toEqual([
      ["2", "L&#x27;application"],
      ["2", "Le site"],
    ]);
    expect(summaries(html)).toEqual([
      "||Version 0.1.1|||24 décembre 2026 · 1 nouveauté||",
      "||Version 0.1.0|||24 décembre 2026 · 2 nouveautés||",
      "||Renfo pour un PR|||Version 0.131 · 16 décembre 2026 · 1 nouveauté||",
      "13 décembre 2026 · 1 version",
    ]);
    expect([...html.matchAll(/<details[^>]*open=""/g)]).toHaveLength(2);
    expect(html).toContain("(aussi Skills)");
    // A version of the app is named once, by its title: its lines do not repeat it.
    expect(html).not.toContain("· 0.1.0");
  });

  it("shows the site alone while no version of the app is published", () => {
    const html = drawn({ installed: null, versions: [], site });

    expect(html).not.toContain("Version installée");
    expect(headings(html).filter(([at]) => at === "2")).toEqual([["2", "Le site"]]);
  });

  it("holds the history of the site in the build", () => {
    expect(changelogSource.installed).toBeNull();
    expect(changelogSource.site.entries.length).toBeGreaterThan(0);
    expect(drawn(changelogSource)).toContain("Historique des nouveautés");
  });
});
