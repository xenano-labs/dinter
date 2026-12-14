import { defineConfig } from "@playwright/test";
export default defineConfig({
  testDir: "./test",
  workers: 2,
  timeout: 75000,
  expect: { timeout: 15000 },
  use: {
    baseURL: "http://127.0.0.1:4189",
    locale: "es-ES",
    viewport: { width: 1366, height: 920 },
    screenshot: "only-on-failure",
  },
  webServer: {
    command: "node test/server.mjs --test",
    url: "http://127.0.0.1:4189/view/",
    reuseExistingServer: false,
  },
  projects: ["chromium", "firefox", "webkit"].map((browserName) => ({
    name: browserName,
    use: { browserName },
  })),
});
