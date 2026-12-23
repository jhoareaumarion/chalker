import { readdirSync } from "node:fs";
import { expect, type Page, test } from "@playwright/test";

// Each component beside the design system's own drawing (examples/), at the width of a phone, in light and dark: both
// are drawn here, by the same browser, so no picture is stored and not one pixel may differ.
test.use({
  baseURL: "http://localhost:4174",
  // Every picture is drawn whole: by default the browser keeps what did not change of the one before, and the edge
  // of what it draws again is not the same to the last bit.
  launchOptions: { args: ["--disable-partial-raster"] },
});
test.describe.configure({ mode: "parallel" });

const pages = readdirSync(new URL("../examples", import.meta.url))
  .filter((file) => file.endsWith(".examples.tsx"))
  .map((file) => file.replace(".examples.tsx", ""));

async function open(page: Page, theme: "light" | "dark") {
  const problems: string[] = [];
  page.on("console", (message) => message.type() === "error" && problems.push(message.text()));
  page.on("pageerror", (error) => problems.push(error.message));
  await page.emulateMedia({ colorScheme: theme, reducedMotion: "reduce" });
  await page.goto("/examples/");
  return problems;
}

/** What the athlete does before some examples look like their specimen. */
const steps: Record<string, (page: Page) => Promise<void>> = {
  "forms/s-choice-1/app": async (page) => {
    await page.getByRole("searchbox").fill("pull");
    await page.getByRole("checkbox", { name: "Pull-up" }).check();
    await page.getByRole("searchbox").fill("lunge");
    await page.getByRole("checkbox", { name: "Walking lunge" }).check();
    await expect(page.getByText("3 mouvements sur 6")).toBeVisible();
  },
  "forms/s-choice-2/app": async (page) => {
    await page.getByRole("searchbox").fill("zercher");
    await expect(page.getByText("Aucun mouvement")).toBeVisible();
  },
  "forms/s-choice-3/app": async (page) => {
    await page.getByRole("searchbox").fill("up");
    await expect(page.getByText("2 mouvements sur 6")).toBeVisible();
  },
};

/** The picture of one side of an example. */
async function picture(page: Page, address: string, target = "body") {
  await page.evaluate((hash) => {
    location.hash = hash;
  }, address);
  await page.waitForFunction((shown) => {
    const icons = [...document.querySelectorAll<SVGUseElement>("#examples use")];
    // The arrows of a row that fits are hidden.
    const visible = icons.filter((use) => use.ownerSVGElement?.getClientRects().length);
    return document.documentElement.dataset.shown === shown && visible.every((use) => use.getBBox().width > 0);
  }, address);
  await steps[address]?.(page);
  // Nothing is under the pointer after a step.
  await page.mouse.move(0, 0);
  await page.evaluate(async () => {
    // A sentence is one text, not the pieces React makes: each piece starts on a fraction of a pixel.
    document.getElementById("examples")?.normalize();
    await document.fonts.load('700 1rem "Barlow Condensed"');
    await document.fonts.ready;
    await Promise.all([...document.images].map((image) => image.decode()));
    if (document.activeElement instanceof HTMLElement) document.activeElement.blur();
    // A specimen is a drawing: its wheels are not turned to their value.
    for (const value of document.querySelectorAll<HTMLElement>(".wheel-col .is-on")) {
      const column = value.closest(".wheel-col");
      const at = [...(value.parentElement?.children ?? [])].indexOf(value);
      if (column) column.scrollTop = at * value.offsetHeight;
    }
    await new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done)));
  });
  return page.locator(target).screenshot({ animations: "disabled" });
}

for (const name of pages) {
  for (const theme of ["light", "dark"] as const) {
    test(`${name} has the look of the design system, ${theme}`, async ({ page }, info) => {
      // As long as its page of specimens: about 10 s for the longest, over 30 s on one busy core.
      test.setTimeout(120_000);
      const problems = await open(page, theme);
      const examples = await page.evaluate((specimen) => window.examples.names[specimen], name);
      expect(examples?.length).toBeGreaterThan(0);
      for (const { name: example, target } of examples ?? []) {
        const design = await picture(page, `${name}/${example}/design`, target);
        const app = await picture(page, `${name}/${example}/app`, target);
        if (design.equals(app)) continue;
        await info.attach(`${example} design`, { body: design, contentType: "image/png" });
        await info.attach(`${example} app`, { body: app, contentType: "image/png" });
        expect.soft(false, `${example} differs from its specimen: see the two pictures attached`).toBe(true);
      }
      expect(problems).toEqual([]);
    });
  }
}

test("a difference of one pixel is seen", async ({ page }) => {
  await open(page, "light");
  const design = await picture(page, "actions/s-btnrow-0/design");
  expect(design.equals(await picture(page, "actions/s-btnrow-0/app"))).toBe(true);
  await page.addStyleTag({ content: ".btn-danger { border-top-left-radius: 7px; }" });
  expect(design.equals(await picture(page, "actions/s-btnrow-0/app"))).toBe(false);
});

test("nothing of the specimens is forgotten", async ({ page }) => {
  await open(page, "light");
  expect(await page.evaluate(() => window.examples.missing)).toEqual([]);
});
