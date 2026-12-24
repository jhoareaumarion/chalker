import { expect, test } from "@playwright/test";
import { androidWithYears } from "./years";

// The entry of a session, its questions and what it saves are in tests/screens/entry.test.tsx. Here, what needs the
// built app on a phone: its process ended in the middle, the keyboard over half of the screen, and the smallest width.
test("a WOD left halfway goes on where it was, and is saved", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 700 });
  const { sqlite } = await androidWithYears(page);
  const title = (name: string) => expect(page.getByRole("heading", { level: 1, name })).toBeVisible();
  const press = (name: string) => page.getByRole("button", { name, exact: true }).click();
  const start = async () => {
    await page.goto("/");
    await title("Accueil");
    // No page leads to the entry yet: its button is on « Accueil » and « Séances ».
    await page.evaluate(() => {
      const link = document.createElement("a");
      link.href = "#/sessions/choose/wod";
      document.body.append(link);
      link.click();
    });
    await page.getByRole("link", { name: "Libre" }).click();
  };
  const fits = async () => expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);

  await start();
  await title("Par quoi ça commence ?");
  await page.getByRole("link", { name: "AMRAP" }).click();
  await fits();
  await press("Continuer");
  await page.getByRole("searchbox").fill("back squ");
  await page.getByRole("link", { name: "Back squat", exact: true }).click();
  await title("Back squat");
  await page.getByRole("textbox", { name: "Reps" }).fill("12");
  await page.getByRole("textbox", { name: "Charge" }).fill("152,5");
  await fits();
  await page.waitForTimeout(400); // the last write of the draft

  await start();
  await title("Back squat");
  await expect(page.getByText("Saisie reprise")).toBeVisible();
  await expect(page.getByRole("textbox", { name: "Reps" })).toHaveValue("12");
  await press("Ajouter");
  await press("Continuer");
  await press("Continuer");
  await title("Une autre partie ?");
  await press("Continuer");
  await title("Date et score");
  await page.setViewportSize({ width: 320, height: 400 }); // the keyboard is open
  const done = page.getByRole("textbox", { name: /^Back squat/ });
  await done.fill("5");
  const [field, bar] = [await done.boundingBox(), await page.locator(".actionbar:visible").boundingBox()];
  expect((field?.y ?? 0) + (field?.height ?? 0)).toBeLessThanOrEqual(bar?.y ?? 0);
  await done.press("Enter");
  await press("Passer");
  await title("Ta séance");
  await press("Enregistrer la séance");

  // Its page says what the session changed, once, and back does not return to the questions.
  await expect(page.getByRole("link", { name: /Nouveau PR à tenter.*Back squat/ })).toContainText("152,5 kg");
  await fits();
  await page.getByRole("link", { name: "Retour" }).click();
  await title("Accueil");

  const file = await sqlite.open("chalker");
  const saved = () =>
    file.query(
      "select count(*) as n from sessions where performed_on = '2026-12-24' and rpe is null and is_planned = 0",
    );
  await expect.poll(async () => (await saved())[0]?.n).toBe(1);
  expect((await file.query("select count(*) as n from session_drafts"))[0]?.n).toBe(0);
  await file.close();
});
