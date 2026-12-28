import { defineConfig } from '@playwright/test';

// Tests of the built dashboard with the real server, a real runner and an example model. `tests/real/setup.ts` starts them.
export default defineConfig({
  testDir: 'tests/real',
  outputDir: 'test-results/real',
  globalSetup: './tests/real/setup.ts',
  timeout: 90000,
  globalTimeout: 1200000,
  workers: 1,
  retries: 0,
  forbidOnly: true,
  reporter: [['list']],
  use: { locale: 'en-US', timezoneId: 'UTC', trace: 'retain-on-failure', screenshot: 'only-on-failure', actionTimeout: 10000, viewport: { width: 1280, height: 860 } },
  expect: { timeout: 15000 },
});
