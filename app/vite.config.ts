import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import react from "@vitejs/plugin-react";
import { type Plugin, runnerImport } from "vite";
import { defineConfig } from "vitest/config";
import type * as Seed from "./src/rules/seed-catalogues";

// Everything ships inside the app: the page may load, call and run nothing else.
const policy = "default-src 'self'; object-src 'none'; base-uri 'none'; form-action 'none'";

/** Only in the built page: the development server needs inline scripts. */
const contentSecurityPolicy: Plugin = {
  name: "content-security-policy",
  apply: "build",
  transformIndexHtml: () => [
    {
      tag: "meta",
      attrs: { "http-equiv": "Content-Security-Policy", content: policy },
      injectTo: "head-prepend",
    },
  ],
};

const file = (path: string) => fileURLToPath(new URL(path, import.meta.url));

/** Stops the build, and the development server, on a catalogue of seed/ that is wrong. */
const checkCatalogues: Plugin = {
  name: "check-catalogues",
  async buildStart() {
    // Loaded by Vite, not imported: Node also reads this file, and the imports of the rules do not suit it.
    const { module } = await runnerImport<typeof Seed>(file("./src/rules/seed-catalogues.ts"));
    const text = (name: keyof Seed.SeedTexts) => {
      const path = file(`../seed/${name}.json`);
      this.addWatchFile(path);
      return readFileSync(path, "utf8");
    };
    module.readSeedCatalogues({
      movements: text("movements"),
      "movement-aliases": text("movement-aliases"),
      skills: text("skills"),
      benchmarks: text("benchmarks"),
      places: text("places"),
      "board-name-rules": text("board-name-rules"),
    });
  },
};

export default defineConfig({
  plugins: [react(), contentSecurityPolicy, checkCatalogues],
  // The design system is read where it is, outside app/ (src/design.ts).
  // The page of examples also shows the pictures of the mockups. The catalogues are those of seed/ (src/catalogues.ts).
  server: { fs: { allow: [".", "../docs/ui-design", "../seed"] } },
  // Never as data: URLs, which the policy refuses and <use> cannot read.
  build: { assetsInlineLimit: 0 },
  test: { include: ["tests/**/*.test.{ts,tsx}"] },
});
