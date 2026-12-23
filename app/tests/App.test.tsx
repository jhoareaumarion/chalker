import { renderToStaticMarkup } from "react-dom/server";
import { expect, it } from "vitest";
import { App } from "../src/App";

it("shows the name of the app", () => {
  expect(renderToStaticMarkup(<App />)).toContain("<h1>Chalker</h1>");
});
