import { defineConfig } from "@playwright/test";

// The built app in Chromium, the engine of the Android app, at the width of a small phone.
const url = "http://localhost:4173";

export default defineConfig({
  testDir: "e2e",
  forbidOnly: true,
  use: { baseURL: url, viewport: { width: 360, height: 740 }, locale: "fr-FR", timezoneId: "Europe/Paris" },
  webServer: {
    command: "npm run build && npm run preview -- --port 4173 --strictPort",
    url,
    reuseExistingServer: false,
  },
});
