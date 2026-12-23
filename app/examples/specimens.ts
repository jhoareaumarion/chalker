import type { Example } from "./example";

const directory = "../../docs/ui-design/design-system/specimens/";
const texts = import.meta.glob<string>("../../docs/ui-design/design-system/specimens/**/*.html", {
  query: "?raw",
  import: "default",
  eager: true,
});
const pictures = import.meta.glob<string>("../../docs/ui-design/mockups/assets/*.png", {
  import: "default",
  eager: true,
});

function page(name: string): Document {
  const text = texts[`${directory}${name}.html`];
  if (text === undefined) throw new Error(`No page of specimens ${name}`);
  const document = new DOMParser().parseFromString(text, "text/html");
  // The notes of the page are not the design.
  for (const note of document.querySelectorAll(".spec-note, .spec-code")) note.remove();
  for (const image of document.querySelectorAll("img")) {
    const file = image.getAttribute("src")?.split("/").at(-1);
    image.src = pictures[`../../docs/ui-design/mockups/assets/${file}`] ?? "";
  }
  return document;
}

/** The drawings the specimens point to with `#i-…`: every page has the same ones. */
export const sprite = page("actions").querySelector(".sprite")?.outerHTML ?? "";

export interface Specimen {
  className: string;
  html: string;
}

/** The markup of the design system an example is compared with. */
export function specimen(pageName: string, example: Example): Specimen {
  if (example.frame) {
    const { body } = page(`frames/${example.frame}`);
    body.querySelector(".sprite")?.remove();
    // The dialog is opened below as the app opens it, with the backdrop of the browser.
    body.querySelector(".spec-backdrop")?.remove();
    return cut(body, "", example);
  }
  const demo = demosOf(page(pageName), example.section)[example.demo ?? 0];
  if (!demo) throw new Error(`No demo ${example.demo ?? 0} in ${pageName}.html#${example.section}`);
  return cut(demo, demo.className.replace("spec-demo", "").trim(), example);
}

function cut(root: Element, className: string, { only, without }: Example): Specimen {
  const removed = Object.keys(without ?? {}).flatMap((selector) => {
    const found = [...root.querySelectorAll(selector)];
    if (found.length === 0) throw new Error(`The specimen has no ${selector}`);
    return found;
  });
  for (const element of removed) element.remove();
  if (only) {
    for (const child of [...root.children]) if (!child.matches(only)) child.remove();
    if (root.children.length === 0) throw new Error(`The specimen has no ${only}`);
  }
  return { className, html: root.innerHTML };
}

function demosOf(document: Document, section: string): Element[] {
  return [...document.querySelectorAll(`section[aria-labelledby="${section}"] .spec-demo`)];
}

/** What a page of specimens draws, for the check that nothing is forgotten: "section demo child". */
export function parts(pageName: string): { section: string; demo: number; element: Element }[] {
  const document = page(pageName);
  return [...document.querySelectorAll("section.spec")].flatMap((section) => {
    const id = section.getAttribute("aria-labelledby") ?? "";
    return demosOf(document, id).flatMap((demo, index) =>
      [...demo.children].map((element) => ({ section: id, demo: index, element })),
    );
  });
}
