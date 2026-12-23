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
  const section = sectionsOf(page(pageName)).find(({ ids }) => ids.includes(example.section));
  const demo = section?.demos[example.demo ?? 0];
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

/** The sections of a page: the ids of their titles, and what they draw. */
function sectionsOf(document: Document): { ids: string[]; demos: Element[] }[] {
  return [...document.querySelectorAll("main > section")].map((section) => {
    const titles = [...section.querySelectorAll("h2[id^='s-']")];
    const ids = titles.map(({ id }) => id);
    const demos = [...section.querySelectorAll(".spec-demo")].map((demo): Element => {
      if (demo.matches("div")) return demo;
      // The frame is on the block itself.
      demo.classList.remove("spec-demo");
      const box = document.createElement("div");
      box.append(demo);
      return box;
    });
    if (demos.length === 0) {
      for (const title of titles) title.remove();
      section.classList.remove("spec");
      demos.push(section);
    }
    return { ids, demos };
  });
}

/** What a page of specimens draws, for the check that nothing is forgotten. */
export function parts(pageName: string): { sections: string[]; demo: number; element: Element }[] {
  return sectionsOf(page(pageName)).flatMap(({ ids, demos }) =>
    demos.flatMap((demo, index) => [...demo.children].map((element) => ({ sections: ids, demo: index, element }))),
  );
}
