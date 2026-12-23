import { StrictMode, useEffect, useLayoutEffect, useRef, useState } from "react";
import { createRoot } from "react-dom/client";
import "../src/design";
import "../../docs/ui-design/design-system/specimens/specimen.css";
import { type Example, type Examples, marker, nameOf } from "./example";
import { parts, specimen, sprite } from "./specimens";

// Every component in its states, beside the design system's own drawing. Development only: `npm run dev`, then
// /examples/. An address #page/example/side shows one side alone, for the comparison (e2e/components.spec.ts).

const pages = Object.values(import.meta.glob<Examples>("./*.examples.tsx", { import: "default", eager: true }));

type Side = "design" | "app";

function Shown({ page, example, side }: { page: string; example: Example; side: Side }) {
  const box = useRef<HTMLDivElement>(null);
  const { className, html } = specimen(page, example);
  useLayoutEffect(() => {
    if (side !== "design" || !box.current) return;
    box.current.innerHTML = html;
    for (const dialog of box.current.querySelectorAll("dialog[open]")) {
      dialog.removeAttribute("open");
      if (dialog instanceof HTMLDialogElement) dialog.showModal();
    }
  }, [side, html]);
  const content =
    side === "design" ? <div ref={box} className={className} /> : <div className={className}>{example.render()}</div>;
  return example.frame ? content : <main className="page">{content}</main>;
}

function One({ address }: { address: string }) {
  const [pageName, exampleName, side] = address.split("/");
  const page = pages.find(({ specimen }) => specimen === pageName);
  const example = page?.examples.find((one) => nameOf(one) === exampleName);
  useEffect(() => {
    document.documentElement.dataset.shown = address;
  }, [address]);
  if (!page || !example) return address;
  return <Shown key={address} page={page.specimen} example={example} side={side === "app" ? "app" : "design"} />;
}

function All() {
  return (
    <main className="page">
      {pages.map((page) => (
        <section key={page.specimen} className="stack">
          <h1>{page.specimen}</h1>
          {page.examples.map((example) => {
            const address = `${page.specimen}/${nameOf(example)}`;
            return (
              <article key={address} className="card stack-sm">
                <h2 className="item-title">{nameOf(example)}</h2>
                <p>
                  <a href={`#${address}/design`}>{"specimen"}</a> · <a href={`#${address}/app`}>{"app"}</a>
                </p>
                {!example.frame && !example.target && example.render()}
              </article>
            );
          })}
        </section>
      ))}
    </main>
  );
}

function App() {
  const [address, setAddress] = useState(location.hash.slice(1));
  useEffect(() => {
    const change = () => setAddress(location.hash.slice(1));
    addEventListener("hashchange", change);
    return () => removeEventListener("hashchange", change);
  }, []);
  return address.includes("/") ? <One address={address} /> : <All />;
}

/** What draws each part of a page of specimens: an example, a reason, or nothing. */
function coverage() {
  return pages.flatMap((page) =>
    parts(page.specimen)
      .filter(({ section, demo, element }) => {
        if (page.leftOut?.[section] ?? page.leftOut?.[`${section} ${demo}`]) return false;
        return !page.examples.some(
          (one) =>
            one.section === section &&
            (one.demo ?? 0) === demo &&
            (!one.only || element.matches(one.only) || Object.keys(one.without ?? {}).some((x) => element.matches(x))),
        );
      })
      .map(
        ({ section, demo, element }) => `${page.specimen}.html#${section} ${demo}: ${element.outerHTML.slice(0, 80)}`,
      ),
  );
}

declare global {
  interface Window {
    examples: { names: Record<string, { name: string; target: string | undefined }[]>; missing: string[] };
  }
}

window.examples = {
  names: Object.fromEntries(
    pages.map((page) => [page.specimen, page.examples.map((one) => ({ name: nameOf(one), target: one.target }))]),
  ),
  missing: coverage(),
};

const root = document.getElementById("examples");
if (!root) throw new Error("index.html has no #examples");
root.dataset.marker = marker;
root.insertAdjacentHTML("beforebegin", sprite);
createRoot(root).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
