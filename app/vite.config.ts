import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import react from "@vitejs/plugin-react";
import { type Plugin, runnerImport } from "vite";
import { defineConfig } from "vitest/config";
import type * as Seed from "./src/rules/seed-catalogues";
import type * as Dev from "./tests/data/dev-server";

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

/** `npm run dev` alone: made-up years in the SQLite of Node, in place of the one of the phone (tests/data/). */
const devDatabase: Plugin = {
  name: "dev-database",
  enforce: "pre",
  apply: (_, { command, isPreview }) => command === "serve" && !isPreview && !process.env.VITEST,
  async resolveId(source, importer) {
    if (!source.endsWith("/android")) return null;
    const found = await this.resolve(source, importer, { skipSelf: true });
    return found?.id === file("./src/storage/android.ts") ? file("./tests/data/dev-sqlite.ts") : found;
  },
  async configureServer(server) {
    const { module } = await runnerImport<typeof Dev>(file("./tests/data/dev-server.ts"));
    const database = await module.devDatabase();
    // Ctrl+C would end the process without its `exit`, and leave the folder of the database behind.
    process.once("SIGINT", () => process.exit());
    process.once("exit", database.remove);
    server.middlewares.use("/dev-database", (request, response) => void database.handle(request, response));
  },
};

export default defineConfig({
  plugins: [react(), contentSecurityPolicy, checkCatalogues, devDatabase],
  // The design system is read where it is, outside app/ (src/design.ts).
  // The page of examples also shows the pictures of the mockups. The catalogues are those of seed/ (src/catalogues.ts).
  server: { fs: { allow: [".", "../docs/ui-design", "../seed"] } },
  // Never as data: URLs, which the policy refuses and <use> cannot read.
  build: { assetsInlineLimit: 0 },
  test: {
    include: ["tests/**/*.test.{ts,tsx}"],
    globalSetup: "tests/temporary-folder.ts",
    // Tests that only compute or draw pages have passed 5 s on a loaded computer. A hang is reported after this long.
    testTimeout: 20_000,
  },
});
