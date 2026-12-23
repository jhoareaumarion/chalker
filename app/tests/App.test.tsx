import { renderToStaticMarkup } from "react-dom/server";
import { expect, it } from "vitest";
import { App } from "../src/App";

it("opens on Accueil, with the five tabs of the site", () => {
  const html = renderToStaticMarkup(<App />);
  expect(html).toContain("<h1>Accueil</h1>");
  const tabs = [...html.matchAll(/<a href="#([^"]*)"( aria-current="page")?><svg.*?<span>(.*?)<\/span>/g)];
  expect(tabs.map(([, address, current, text]) => [address, Boolean(current), text])).toEqual([
    ["/", true, "Accueil"],
    ["/sessions", false, "Séances"],
    ["/prs", false, "Haltéro"],
    ["/skills", false, "Skills"],
    ["/profile", false, "Profil"],
  ]);
});
