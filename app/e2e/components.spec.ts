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

/** The picture of one side of an example. */
async function picture(page: Page, address: string, target = "body") {
  await page.evaluate((hash) => {
    location.hash = hash;
  }, address);
  await page.waitForFunction((shown) => {
    const drawn = [...document.querySelectorAll<SVGUseElement>("#examples use")];
    return document.documentElement.dataset.shown === shown && drawn.every((use) => use.getBBox().width > 0);
  }, address);
  await page.evaluate(async () => {
    // A sentence is one text, not the pieces React makes: each piece starts on a fraction of a pixel.
    document.getElementById("examples")?.normalize();
    await document.fonts.load('700 1rem "Barlow Condensed"');
    await document.fonts.ready;
    await Promise.all([...document.images].map((image) => image.decode()));
    if (document.activeElement instanceof HTMLElement) document.activeElement.blur();
    await new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done)));
  });
  return page.locator(target).screenshot({ animations: "disabled" });
}

for (const name of pages) {
  for (const theme of ["light", "dark"] as const) {
    test(`${name} has the look of the design system, ${theme}`, async ({ page }, info) => {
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
