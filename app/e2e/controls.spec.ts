import { expect, type Page, test } from "@playwright/test";

// The controls with the keyboard, the focus and the names a screen reader says, on the scenes of the examples page.
test.use({ baseURL: "http://localhost:4174" });
test.describe.configure({ mode: "parallel" });

const scene = async (page: Page, name: string) => {
  await page.goto(`/examples/#scene/${name}`);
};
const button = (page: Page, name: string) => page.getByRole("button", { name, exact: true });
const result = (page: Page) => page.locator("output").last();

test("a question keeps the focus and gives it back", async ({ page }) => {
  await scene(page, "confirm");
  const opener = button(page, "Supprimer la séance");
  const dialog = page.getByRole("dialog", { name: "Supprimer cette séance ?" });

  await opener.press("Enter");
  await expect(dialog).toBeVisible();
  await expect(button(page, "Annuler")).toBeFocused();
  // Around the dialog, never to the page behind it.
  for (let press = 0; press < 4; press++) {
    await page.keyboard.press("Tab");
    expect(await page.evaluate(() => document.activeElement?.closest("dialog, body")?.tagName)).toMatch(
      /^(DIALOG|BODY)$/,
    );
    await expect(opener).not.toBeFocused();
  }

  await page.keyboard.press("Escape");
  await expect(dialog).toBeHidden();
  await expect(opener).toBeFocused();

  await opener.press("Enter");
  await button(page, "Annuler").press("Enter");
  await expect(dialog).toBeHidden();
  await expect(opener).toBeFocused();

  await opener.press("Enter");
  await page.mouse.click(5, 5);
  await expect(dialog).toBeHidden();
  await expect(result(page)).toHaveText("rien");

  await opener.press("Enter");
  await button(page, "Supprimer").press("Enter");
  await expect(dialog).toBeHidden();
  await expect(result(page)).toHaveText("supprimée");
});

test("a question can be left with Escape as many times as it is asked", async ({ page }) => {
  await scene(page, "confirm");
  for (let time = 0; time < 3; time++) {
    await button(page, "Supprimer la séance").press("Enter");
    await expect(page.getByRole("dialog")).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(page.getByRole("dialog")).toBeHidden();
  }
});

test("a sheet opens on its first choice", async ({ page }) => {
  await scene(page, "sheet");
  await button(page, "Prévoir").press("Enter");
  await expect(page.getByRole("dialog", { name: "Prévoir une séance" })).toBeVisible();
  await expect(page.getByRole("link", { name: "Séance PR" })).toBeFocused();
  await page.keyboard.press("Tab");
  await expect(page.getByRole("link", { name: "Renfo" })).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(button(page, "Prévoir")).toBeFocused();
});

test("a menu closes on a choice, on Escape and on a tap elsewhere", async ({ page }) => {
  await scene(page, "menu");
  const opener = page.getByLabel("Actions pour Row");
  const remove = button(page, "Retirer");

  await opener.press("Enter");
  await expect(button(page, "Monter")).toBeDisabled();
  await remove.focus();
  await page.keyboard.press("Escape");
  await expect(remove).toBeHidden();
  await expect(opener).toBeFocused();

  await opener.press("Enter");
  await page.mouse.click(5, 300);
  await expect(remove).toBeHidden();

  await opener.press("Enter");
  await remove.press("Enter");
  await expect(remove).toBeHidden();
  await expect(result(page)).toHaveText("retiré");
});

test("a wheel turns with the keys, between its bounds", async ({ page }) => {
  await scene(page, "duration");
  await expect(page.getByRole("group", { name: "Durée", exact: true })).toBeVisible();
  const minutes = page.getByRole("spinbutton", { name: "Durée : minutes" });
  const seconds = page.getByRole("spinbutton", { name: "Durée : secondes" });
  await expect(minutes).toHaveAttribute("aria-valuetext", "1 min");
  await expect(seconds).toHaveAttribute("aria-valuetext", "30 s");

  await minutes.press("ArrowUp");
  await expect(result(page)).toHaveText("150");
  await seconds.press("ArrowDown");
  await expect(result(page)).toHaveText("145");
  await seconds.press("End");
  await expect(result(page)).toHaveText("175");
  await minutes.press("PageUp");
  await expect(result(page)).toHaveText("475");
  await minutes.press("End");
  await expect(result(page)).toHaveText("600");
  // Ten minutes is the most: the seconds come back to 0.
  await seconds.press("ArrowUp");
  await expect(result(page)).toHaveText("600");
  await expect(seconds).toHaveAttribute("aria-valuenow", "0");
  await minutes.press("Home");
  await expect(result(page)).toHaveText("10");
  await expect(seconds).toHaveAttribute("aria-valuenow", "10");
});

test("a wheel turns by scrolling and by a tap, in step with its tiles", async ({ page }) => {
  await scene(page, "duration");
  const minutes = page.getByRole("spinbutton", { name: "Durée : minutes" });
  const row = await minutes
    .locator("li")
    .first()
    .evaluate((li: HTMLElement) => li.offsetHeight);
  const top = () => minutes.evaluate((column) => Math.round(column.scrollTop));

  await expect.poll(top).toBe(row);
  await minutes.evaluate((column, height) => column.scrollBy(0, 3 * height), row);
  await expect(result(page)).toHaveText("270");
  await expect(page.getByRole("radio", { checked: true })).toHaveCount(0);

  await page.getByRole("radio", { name: "120 s" }).click();
  await expect(result(page)).toHaveText("120");
  await expect.poll(top).toBe(2 * row);

  await minutes.locator("li").nth(3).click();
  await expect(result(page)).toHaveText("180");

  // Out of the bounds: the column goes back.
  await minutes.press("End");
  await expect(result(page)).toHaveText("600");
  const seconds = page.getByRole("spinbutton", { name: "Durée : secondes" });
  await seconds.evaluate((column, height) => column.scrollBy(0, 4 * height), row);
  await expect.poll(() => seconds.evaluate((column) => Math.round(column.scrollTop))).toBe(0);
  await expect(result(page)).toHaveText("600");
});

test("an optional measurement opens on its wheel, and can be taken back", async ({ page }) => {
  await scene(page, "measure");
  const row = page.locator("summary");
  await expect(row).toHaveText(/Poids \(facultatif\)\s*Ajouter/);

  await row.press("Enter");
  const wheel = page.getByRole("spinbutton", { name: "Poids : kilos" });
  await expect(wheel).toHaveAttribute("aria-valuetext", "70,0 kilos");
  await wheel.press("ArrowUp");
  await expect(row).toContainText("70,1 kg");
  // Measured once it is on screen.
  await expect(wheel.locator(".is-on")).toBeInViewport();

  await button(page, "Retirer").press("Enter");
  await expect(wheel).toBeHidden();
  await expect(row).toBeFocused();
  await expect(row).toContainText("Ajouter");
});

test("a time is typed as digits", async ({ page }) => {
  await scene(page, "time");
  const time = page.getByLabel("Temps");
  await time.pressSequentially("1342");
  await expect(time).toHaveValue("13:42");
  await time.press("Backspace");
  await expect(time).toHaveValue("1:34");
  await time.fill("");
  await expect(result(page)).toHaveText("vide");
  await time.pressSequentially("175");
  await expect(time).toHaveValue("1:75");
  await time.blur();
  await expect(time).toHaveValue("2:15");
});

test("the buttons of a stepper stop at its bounds", async ({ page }) => {
  await scene(page, "stepper");
  const count = page.getByRole("textbox", { name: "Nombre de tours" });
  await expect(count).toHaveAccessibleDescription("De 1 à 4.");
  const more = button(page, "Un tour de plus");
  for (const expected of ["3", "4", "4"]) {
    await more.press("Enter");
    await expect(count).toHaveValue(expected);
  }
  await count.fill("");
  await button(page, "Un tour de moins").press("Enter");
  await expect(count).toHaveValue("1");
});

test("sets are added, copied and removed with the keyboard", async ({ page }) => {
  await scene(page, "sets");
  const cell = (name: string) => page.getByRole("textbox", { name });

  await button(page, "Ajouter une série").press("Enter");
  await expect(result(page)).toHaveText("10×60 8×70 8×70");
  await expect(cell("Série 3 : reps")).toBeFocused();

  await cell("Série 2 : charge").fill("72,5");
  await button(page, "Copier la série 2 sur toutes").press("Enter");
  await expect(result(page)).toHaveText("8×72,5 8×72,5 8×72,5");
  await expect(cell("Série 2 : reps")).toBeFocused();
  await expect(page.getByRole("button", { name: /^Copier/ })).toHaveCount(0);

  await page.getByRole("checkbox", { name: "Série 1 : échauffement" }).press("Space");
  await expect(result(page)).toHaveText("8×72,5 é 8×72,5 8×72,5");

  await button(page, "Ajouter une série").press("Enter");
  await expect(button(page, "Ajouter une série")).toBeDisabled();

  await button(page, "Retirer la série 4").press("Enter");
  await expect(button(page, "Retirer la série 3")).toBeFocused();
  await button(page, "Retirer la série 1").press("Enter");
  await expect(button(page, "Retirer la série 1")).toBeFocused();
  await page.keyboard.press("Enter");
  await expect(button(page, "Retirer la série 1")).toBeDisabled();
});

test("movements are searched, ticked and added", async ({ page }) => {
  await scene(page, "picker");
  await button(page, "Ajouter").press("Enter");
  const search = page.getByRole("searchbox", { name: "Rechercher un mouvement" });
  const add = page.getByRole("button", { name: /^Ajouter la sélection/ });
  await expect(page.getByRole("region", { name: "Ajouter des mouvements" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Ajouter des mouvements" })).toBeFocused();
  await expect(add).toBeDisabled();
  await expect(page.getByRole("checkbox")).toHaveCount(0);

  // Without accents, hyphens or capitals.
  await search.fill("epaule jete");
  await search.press("Enter");
  await page.getByRole("checkbox", { name: "Épaulé-jeté" }).press("Space");
  await expect(page.locator("[role=status]")).toContainText("epaule jete");

  await search.fill("up");
  await expect(page.getByRole("checkbox")).toHaveCount(2);
  await page.getByRole("checkbox", { name: "Pull-up" }).press("Space");
  await expect(page.getByText(/masqué par la recherche : Épaulé-jeté/)).toBeVisible();

  await button(page, "Effacer la recherche").press("Enter");
  await expect(search).toBeFocused();
  await expect(search).toHaveValue("");

  await page.locator("summary", { hasText: "Haltéro" }).press("Enter");
  await expect(page.getByRole("checkbox", { name: "Thruster · déjà dans la partie" })).toBeEnabled();

  await add.press("Enter");
  await expect(result(page)).toHaveText("epaule-jete pull-up");
  await expect(button(page, "Ajouter")).toBeFocused();
});

test("a movement that is not in the catalogue is named", async ({ page }) => {
  await scene(page, "picker");
  await button(page, "Ajouter").press("Enter");
  await page.getByRole("searchbox").fill("zercher squat");
  await expect(page.getByLabel("Nom du mouvement")).toHaveValue("Zercher squat");
  await button(page, "Ajouter au catalogue et à la partie").press("Enter");
  await expect(result(page)).toHaveText("nouveau : Zercher squat");
  await button(page, "Fermer le choix des mouvements").press("Enter");
  await expect(button(page, "Ajouter")).toBeFocused();
});

test("a movement is replaced by one tap", async ({ page }) => {
  await scene(page, "replacer");
  await page.locator("summary", { hasText: "Gym" }).press("Enter");
  await expect(button(page, "Pull-up (actuel)")).toBeDisabled();
  await button(page, "Muscle-up").press("Enter");
  await expect(result(page)).toHaveText("muscle-up");
});

test("a level is said in words", async ({ page }) => {
  await scene(page, "level");
  const level = page.getByRole("slider", { name: "Ma meilleure série" });
  await expect(level).toHaveAttribute("aria-valuetext", "1re rep · 1 rep");
  await level.press("ArrowRight");
  await expect(level).toHaveAttribute("aria-valuetext", "En progrès · 5 reps");
});

test("a refused form says why and leads to the field", async ({ page }) => {
  await scene(page, "refused");
  const send = button(page, "Enregistrer");
  const summary = page.getByRole("alert", { name: "Le max n'a pas été enregistré : 1 point à corriger" });
  await send.press("Enter");
  await expect(summary).toBeFocused();
  await send.press("Enter");
  await expect(summary).toBeFocused();
  await page.getByRole("link", { name: "Charge : elle doit être supérieure à 0" }).press("Enter");
  const load = page.getByRole("textbox", { name: "Charge" });
  await expect(load).toBeFocused();
  await expect(load).toHaveAccessibleDescription("Elle doit être supérieure à 0.");
  await expect(load).toHaveAttribute("aria-invalid", "true");
});

test("the parts of a page are shown one at a time, without a step to go back through", async ({ page }) => {
  await scene(page, "tabs");
  await expect(page.getByRole("heading", { name: "Contenu" })).toBeVisible();
  const steps = await page.evaluate(() => history.length);
  await page.getByRole("link", { name: "Effort" }).press("Enter");
  await expect(page.getByRole("heading", { name: "Effort" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Contenu" })).toBeHidden();
  await expect(page.getByRole("link", { name: "Effort" })).toHaveAttribute("aria-current", "true");
  expect(await page.evaluate(() => history.length)).toBe(steps);
});

test("the section on screen is marked as the page scrolls", async ({ page }) => {
  await scene(page, "anchors");
  const current = page.getByRole("navigation", { name: "Sections de la page" }).locator("[aria-current=true]");
  await expect(current).toHaveText("Contenu");
  await page.getByRole("link", { name: "Effort" }).press("Enter");
  await expect(current).toHaveText("Effort");
  await expect(page.getByRole("heading", { name: "Effort" })).toBeInViewport();
  await page.evaluate(() => scrollTo(0, document.documentElement.scrollHeight));
  await expect(current).toHaveText("Corps");
  await page.evaluate(() => scrollTo(0, 0));
  await expect(current).toHaveText("Contenu");
});
