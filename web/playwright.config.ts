import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end tests against the running Compose stack (`docker compose up -d --build`), so they
 * exercise nginx, the API, SQL Server and the real auth cookies together.
 */
export default defineConfig({
  testDir: './e2e',
  // README media capture runs on demand (`npm run docs:media`), not with the suite.
  testIgnore: process.env['CAPTURE_MEDIA'] ? [] : ['media/**'],
  fullyParallel: false,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 1 : 0,
  workers: 1,
  reporter: process.env['CI'] ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: process.env['E2E_BASE_URL'] ?? 'http://localhost:4200',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      // Locally use the installed Chrome; CI installs Playwright's Chromium.
      use: { ...devices['Desktop Chrome'], channel: process.env['CI'] ? undefined : 'chrome' },
    },
  ],
});
