import { fileURLToPath } from "node:url";
import { defineConfig } from "vite";

// The storage tests as an app for Android, in place of Chalker test: docs/how-to/write-a-migration-of-the-app.md.

const file = (path: string) => fileURLToPath(new URL(path, import.meta.url));

export default defineConfig({
  root: "tests/storage/on-a-phone",
  base: "./",
  resolve: {
    alias: [
      { find: /^vitest$/, replacement: file("tests/storage/on-a-phone/vitest.ts") },
      { find: /^\.\/node$/, replacement: file("tests/storage/phone.ts") },
      { find: /^\.\.\/storage\/node$/, replacement: file("tests/storage/phone.ts") },
      { find: /^\.\/node-files$/, replacement: file("tests/backup/phone-files.ts") },
      { find: /^\.\.\/backup\/node-files$/, replacement: file("tests/backup/phone-files.ts") },
    ],
  },
  build: { outDir: file("dist"), emptyOutDir: true, target: "es2023" },
});
