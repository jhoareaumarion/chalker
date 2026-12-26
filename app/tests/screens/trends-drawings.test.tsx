// @vitest-environment happy-dom
import { renderToStaticMarkup } from "react-dom/server";
import { expect, vi } from "vitest";
import type { LoadTrend, NightGaps } from "../../src/rules/trends";
import { LoadBarsChart, NightGapsChart } from "../../src/screens/trends/TrendCharts";
import { compare } from "../comparison/compare";
import { coordinate } from "../rules/drawing";

// What the screen draws, element by element, against what the site draws for the same trend and nights.

// The texts as the cases give them: their key and what fills them.
vi.mock("../../src/screens/trends/words", () => ({
  texts: (key: string, ...slots: string[]) => [key, ...slots].join("|"),
}));

/** The names that Drawing.cs leaves out, and those it keeps whatever they say. */
const LEFT_OUT = ["class", "viewBox", "role", "rx", "text-anchor"];

/** The coordinates that the site writes as they are; the others have one decimal. */
function written(element: Element, name: string, value: string): string {
  const line = element.tagName === "line" && element.classList.contains("lc-grid") && name.startsWith("x");
  const fixed =
    line ||
    name === "r" ||
    name === "aria-label" ||
    (element.tagName === "text" && ((name === "x" && value === "28") || (name === "y" && value === "133")));
  if (fixed) return value;
  if (name !== "points") return coordinate(Number(value));
  return value
    .split(" ")
    .map((point) => point.split(",").map(Number).map(coordinate).join(","))
    .join(" ");
}

function lines(html: string): string[] | null {
  if (html === "") return null;
  const root = document.createElement("div");
  root.innerHTML = html;
  // The groups that hold a line and its value are not on the site.
  return [...root.querySelectorAll("*")]
    .filter((element) => element.tagName !== "g")
    .map((element) => {
      const name = [element.tagName, ...element.classList].join(".");
      const values = [...element.attributes]
        .filter((a) => !LEFT_OUT.includes(a.name))
        .map((a) => `${a.name}=${written(element, a.name, a.value)}`);
      const text = element.children.length === 0 && element.textContent ? [element.textContent] : [];
      return [name, ...values, ...text].join(" ");
    });
}

type Input = { trend: LoadTrend; points: NightGaps[] | null } | { values: number[] } | { loads: number[] };

// The words of the gaps and of the loads are compared with the rules.
compare("trend-drawings", (input: Input) => {
  if (!("trend" in input)) return expect.anything();
  const { trend, points } = input;
  return {
    load: lines(renderToStaticMarkup(<LoadBarsChart trend={trend} />)),
    nights: points && lines(renderToStaticMarkup(<NightGapsChart points={points} trend={trend} />)),
  };
});
