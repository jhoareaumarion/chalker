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

test("the back button of Android closes a sheet and does nothing else", async ({ page }) => {
  await scene(page, "sheet");
  const back = () => page.evaluate(async (file) => (await import(file)).back(), "/src/navigation.ts");
  const sheet = page.getByRole("dialog", { name: "Prévoir une séance" });
  for (let time = 0; time < 2; time++) {
    await button(page, "Prévoir").press("Enter");
    await expect(sheet).toBeVisible();
    await back();
    await expect(sheet).toBeHidden();
    await expect(button(page, "Prévoir")).toBeFocused();
  }
  // A page opened from the sheet comes back to a closed sheet.
  await button(page, "Prévoir").press("Enter");
  await page.getByRole("link", { name: "Renfo" }).click();
  await expect(sheet).toBeHidden();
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

const inRow = (page: Page, selector: string) =>
  page.locator(selector).evaluate((row) => {
    const box = row.getBoundingClientRect();
    return [...row.children]
      .filter((item) => {
        const { left, right } = item.getBoundingClientRect();
        return left >= box.left - 1 && right <= box.right + 1;
      })
      .map((item) => item.querySelector("h3, .tile-name, .picker-name")?.textContent);
  });

test("the movements of a session move one at a time, and a tap on them opens it", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  await scene(page, "tiles");
  const next = button(page, "Mouvement suivant");
  // The row that fits has no arrows.
  await expect(next).toHaveCount(1);
  await expect(button(page, "Mouvement précédent")).toHaveAttribute("aria-disabled", "true");
  const tiles = ".session-fold:first-child .tiles";
  expect(await inRow(page, tiles)).toEqual(["Pull-up", "Box jump"]);
  await next.press("Enter");
  await expect.poll(() => inRow(page, tiles)).toEqual(["Box jump", "Back squat"]);
  // At the end the arrow is dimmed and keeps the focus.
  for (let press = 0; press < 6; press++) await page.keyboard.press("Enter");
  await expect(next).toHaveAttribute("aria-disabled", "true");
  await expect(next).toBeFocused();
  await expect(button(page, "Mouvement précédent")).toHaveAttribute("aria-disabled", "false");
  await page.getByText("Burpee").click();
  await expect(page).toHaveURL(/#opened$/);
});

test("the skillsets open on the current one and move by three", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  await scene(page, "skillsets");
  const shown = () => inRow(page, ".picker-row");
  await expect(page.getByRole("navigation", { name: "Skillset" }).locator("[aria-current=page]")).toContainText(
    "Jambes",
  );
  await expect.poll(shown).toEqual(["Gainage", "Jambes", "Corde"]);
  await button(page, "Skillsets précédents").press("Enter");
  await expect.poll(shown).toEqual(["Tirage", "Poussée et anneaux", "Inversion"]);
  await expect(button(page, "Skillsets précédents")).toHaveAttribute("aria-disabled", "true");
  await expect(page.getByRole("link", { name: "Tirage 1/4 acquis" })).toBeVisible();
  await button(page, "Skillsets suivants").press("Enter");
  await button(page, "Skillsets suivants").press("Enter");
  await expect.poll(shown).toEqual(["Jambes", "Corde", "Cardio"]);
  await expect(button(page, "Skillsets suivants")).toHaveAttribute("aria-disabled", "true");
  await page.setViewportSize({ width: 900, height: 740 });
  await expect(button(page, "Skillsets suivants")).toHaveCount(0);
});

test("the cards to do say which one is on screen", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  await scene(page, "todo");
  await expect(page.getByText("1 / 3")).toBeVisible();
  await button(page, "Carte suivante").press("Enter");
  await expect(page.getByText("2 / 3")).toBeVisible();
  await page.keyboard.press("Enter");
  await expect(page.getByText("3 / 3")).toBeVisible();
  await expect(button(page, "Carte suivante")).toHaveAttribute("aria-disabled", "true");
  await button(page, "Carte précédente").press("Enter");
  await expect(page.getByText("2 / 3")).toBeVisible();
});

test("an effort is chosen with the arrows, said in words and taken back", async ({ page }) => {
  await scene(page, "effort");
  const question = page.getByRole("group", { name: "Comment était ta séance, dans son ensemble ? (RPE)" });
  await expect(question.getByText("Touche un chiffre pour voir ce qu’il veut dire.")).toBeVisible();
  await question.getByRole("radio", { name: "6", exact: true }).press("Space");
  await page.keyboard.press("ArrowRight");
  await expect(result(page)).toHaveText("7");
  await expect(question.locator(".rpe-say:visible")).toHaveText(/^7 · Assez difficile/);
  await question.getByRole("radio", { name: "Effacer la note" }).press("Space");
  await expect(result(page)).toHaveText("null");
});

test("tiles are chosen as boxes, or one among several", async ({ page }) => {
  await scene(page, "choices");
  await page.getByRole("checkbox", { name: "Tirage 5 sur 12 acquis" }).press("Space");
  await page.getByRole("checkbox", { name: /^Gainage/ }).press("Space");
  await page.getByRole("radio", { name: "base" }).press("ArrowRight");
  await expect(result(page)).toHaveText("Tirage, Gainage, force");
  await page.getByRole("checkbox", { name: /^Tirage/ }).press("Space");
  await expect(result(page)).toHaveText("Gainage, force");
});

test("a complete last round has nothing more to type", async ({ page }) => {
  await scene(page, "amrap");
  const reps = page.getByRole("textbox", { name: "Pull-up" });
  await expect(reps).toHaveAccessibleDescription("/ 10");
  await expect(page.getByRole("textbox", { name: "Tours complets" })).toHaveValue("5");
  await reps.fill("9");
  await expect(page.getByRole("status", { name: "Reps en plus" })).toHaveText("9");
  await page.getByRole("radio", { name: "Tour incomplet" }).press("ArrowRight");
  await expect(reps).toBeHidden();
  await expect(page.getByRole("status", { name: "Reps en plus" })).toHaveText("0");
});

test("what is folded opens with the keyboard", async ({ page }) => {
  await scene(page, "folds");
  const change = button(page, "Changer de barre");
  await expect(change).toHaveAttribute("aria-expanded", "false");
  await change.press("Enter");
  await expect(change).toHaveAttribute("aria-expanded", "true");
  await expect(page.getByRole("group", { name: "Quelle barre utilises-tu ?" })).toBeVisible();
  await page.getByText("Autre date ou une note").press("Enter");
  await expect(page.getByText("Date", { exact: true })).toBeVisible();
});
