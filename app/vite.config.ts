import react from "@vitejs/plugin-react";
import type { Plugin } from "vite";
import { defineConfig } from "vitest/config";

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

export default defineConfig({
  plugins: [react(), contentSecurityPolicy],
  // The design system is read where it is, outside app/ (src/design.ts).
  // The page of examples also shows the pictures of the mockups.
  server: { fs: { allow: [".", "../docs/ui-design"] } },
  // Never as data: URLs, which the policy refuses and <use> cannot read.
  build: { assetsInlineLimit: 0 },
  test: { include: ["tests/**/*.test.{ts,tsx}"] },
});
