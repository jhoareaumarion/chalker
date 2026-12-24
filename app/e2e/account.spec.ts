import { expect, type Page, test } from "@playwright/test";
import { android } from "./android";

const main = (page: Page) => page.getByRole("main");
const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const button = (page: Page, name: string) => main(page).getByRole("button", { name, exact: true });

/** Follows a link, as « Reprendre mon carnet du site » of the first opening. */
const follow = async (page: Page, href: string) => {
  // The app first reads its data: until then no page is there to hold the link.
  await expect(title(page, "Accueil")).toBeVisible();
  await page.evaluate((address) => {
    const link = document.createElement("a");
    link.href = address;
    document.querySelector("#contenu")?.append(link);
    link.click();
    link.remove();
  }, href);
};

const profile = async (page: Page) => {
  await page.goto("/");
  await page.getByRole("navigation").getByRole("link", { name: "Profil" }).click();
};

test("before the copy, each way the sign-in can end is said, then the copy opens", async ({ page }) => {
  const phone = await android(page, undefined, undefined, { signIn: { problem: "offline" } });
  await page.goto("/");
  await follow(page, "#/import/sign-in");
  await expect(title(page, "Reprendre ton carnet du site")).toBeFocused();
  await expect(main(page)).toContainText(
    "Tes séances, tes PRs, tes skills et ton profil sont copiés sur ce téléphone.",
  );
  await button(page, "Ouvrir le site").click();
  await expect.poll(phone.calls).toContain("Account.openSite");

  await button(page, "Me connecter").click();
  await expect(page.getByRole("alert")).toContainText("Pas de réseau");
  await expect(title(page, "Reprendre ton carnet du site")).toBeFocused();

  await phone.homelabIs({ signIn: { problem: "unavailable" } });
  await button(page, "Réessayer").click();
  await expect(page.getByRole("alert")).toContainText("Connexion indisponible");

  await phone.homelabIs({ signIn: { result: "left" } });
  await button(page, "Réessayer").click();
  await expect(page.getByRole("status")).toContainText("La connexion n’est pas terminée");

  await phone.homelabIs({ signIn: { result: "refused", name: "autre@exemple.fr" } });
  await button(page, "Me connecter").click();
  await expect(title(page, "Ce compte n’a pas accès à Chalker")).toBeFocused();
  await expect(main(page)).toContainText("Le compte autre@exemple.fr ne fait pas partie du groupe.");

  await phone.homelabIs({});
  await button(page, "Utiliser un autre compte").click();
  await expect.poll(phone.calls).toContain("Account.signIn another");
  // The copy takes the place of the sign-in: back leads to the screen before.
  await expect(title(page, "Ce compte n’a pas accès à Chalker")).toBeHidden();
  await phone.back();
  await expect(title(page, "Accueil")).toBeVisible();
});

test("« Retour » on a refused account leads to the screen before the sign-in", async ({ page }) => {
  await android(page, undefined, undefined, { signIn: { result: "refused", name: "autre@exemple.fr" } });
  await page.goto("/");
  await follow(page, "#/import/sign-in");
  await button(page, "Me connecter").click();
  await button(page, "Retour").click();
  await expect(title(page, "Accueil")).toBeVisible();
});

test("Profil signs in and out, and says that the logbook stays", async ({ page }) => {
  const phone = await android(page);
  await profile(page);
  const connection = page.getByRole("region", { name: "Connexion" });
  await expect(connection).toContainText("Rien ne demande de connexion, sauf importer et sauvegarder.");
  await phone.homelabIs({ signIn: { problem: "offline" } });
  await button(page, "Me connecter").click();
  await expect(page.getByRole("alert")).toContainText("Pas de réseau");

  await phone.homelabIs({});
  await button(page, "Me connecter").click();
  await expect(connection).toContainText("athlete@exemple.fr");
  await expect(connection).toContainText("Ton carnet reste sur ce téléphone.");
  await expect(page.getByRole("alert")).toBeHidden();

  await button(page, "Se déconnecter").click();
  await expect(page.getByRole("status")).toContainText("Déconnexion faite");
  await expect(page.getByRole("status")).toContainText("Ton carnet est toujours sur ce téléphone.");
  await expect(title(page, "Profil")).toBeFocused();

  // From here, a refused account has the whole screen, and back closes it.
  await phone.homelabIs({ signIn: { result: "refused", name: "autre@exemple.fr" } });
  await button(page, "Me connecter").click();
  await expect(title(page, "Ce compte n’a pas accès à Chalker")).toBeVisible();
  await phone.back();
  await expect(title(page, "Profil")).toBeVisible();
  await expect(page.getByRole("status")).toBeHidden();
});

for (const colorScheme of ["light", "dark"] as const) {
  test(`the screens fit a small phone and a large text, ${colorScheme}`, async ({ page }, info) => {
    const name = "un.nom.vraiment.tres.long.pour.une.adresse@exemple.fr";
    await page.emulateMedia({ colorScheme });
    const phone = await android(page, undefined, undefined, { signIn: { result: "refused", name } });
    await page.goto("/");
    const fits = async (screen: string) => {
      for (const [width, text] of [
        [320, "100%"],
        [360, "100%"],
        [360, "200%"],
      ] as const) {
        await page.setViewportSize({ width, height: 740 });
        await page.evaluate((size) => {
          document.documentElement.style.fontSize = size;
        }, text);
        const wide = await page.evaluate(() => document.documentElement.scrollWidth);
        expect(wide, `${screen} ${width} ${text}`).toBe(width);
        const path = info.outputPath(`${screen}-${width}-${parseInt(text, 10)}.png`);
        await page.screenshot({ path, fullPage: true });
      }
      await page.evaluate(() => {
        document.documentElement.style.fontSize = "";
      });
    };
    await follow(page, "#/import/sign-in");
    await fits("sign-in");
    await button(page, "Me connecter").click();
    await expect(title(page, "Ce compte n’a pas accès à Chalker")).toBeVisible();
    await fits("refused");
    await phone.homelabIs({ signIn: { problem: "unavailable" } });
    await button(page, "Utiliser un autre compte").click();
    await expect(page.getByRole("alert")).toBeVisible();
    await fits("unavailable");
    await phone.homelabIs({ signIn: { result: "signed-in", name } });
    await button(page, "Réessayer").click();
    // The copy, which has no tabs, and nothing to copy here.
    await expect(title(page, "La copie s’est arrêtée")).toBeVisible();
    await phone.back();
    await page.getByRole("navigation").getByRole("link", { name: "Profil" }).click();
    await expect(button(page, "Se déconnecter")).toBeVisible();
    await fits("profile");
    await button(page, "Se déconnecter").click();
    await expect(page.getByRole("status")).toBeVisible();
    await fits("signed-out");
  });
}
