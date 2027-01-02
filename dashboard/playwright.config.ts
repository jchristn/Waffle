import { defineConfig } from '@playwright/test';

// Two ports in a row. Another pair lets two checkouts test at the same time.
const given = Number(process.env.WAFFLE_E2E_PORT);
const mock = Number.isInteger(given) && given >= 1024 && given < 65535 ? given : 18841;
const web = mock + 1;
/** Another folder with a build, for the same reason. */
const built = process.env.WAFFLE_E2E_DIST ?? 'dist';

// Every test runs against the built dashboard and the mock API. No test reaches a real server.
export default defineConfig({
  testDir: 'tests/e2e',
  outputDir: 'test-results',
  // The computers of GitHub need several times as long for the scans of whole pages.
  timeout: process.env.CI ? 90000 : 45000,
  workers: 4,
  retries: 0,
  forbidOnly: true,
  reporter: [['list']],
  // The flows change data, stop runs and restart the mock server, so they come last and one at a time.
  projects: [{ name: 'pages', testMatch: ['pages.spec.ts', 'charts.spec.ts', 'codes.spec.ts', 'settings.spec.ts', 'numbers.spec.ts', 'tables.spec.ts', 'results.spec.ts', 'leaderboard.spec.ts', 'hints.spec.ts', 'hint-dialogs.spec.ts', 'menus.spec.ts', 'resume.spec.ts', 'tests.spec.ts'], fullyParallel: true }, { name: 'runs', testMatch: 'runs.spec.ts', dependencies: ['pages'] }, { name: 'flows', testMatch: ['flows.spec.ts', 'admin.spec.ts', 'editor.spec.ts', 'cases.spec.ts', 'packs.spec.ts'], workers: 1, dependencies: ['runs'] }],
  use: { baseURL: `http://127.0.0.1:${web}`, locale: 'en-US', timezoneId: 'UTC', trace: 'retain-on-failure', screenshot: 'only-on-failure', actionTimeout: 8000, viewport: { width: 1280, height: 860 }, permissions: ['clipboard-read', 'clipboard-write'] },
  webServer: [
    { command: 'node mock/server.ts', env: { WAFFLE_MOCK_PORT: String(mock) }, url: `http://127.0.0.1:${mock}/health`, reuseExistingServer: false },
    { command: `npx vite preview --port ${web} --strictPort --outDir ${built}`, env: { WAFFLE_API_URL: `http://127.0.0.1:${mock}` }, url: `http://127.0.0.1:${web}/`, reuseExistingServer: false },
  ],
});
