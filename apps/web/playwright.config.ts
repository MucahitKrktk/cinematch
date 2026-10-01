import { defineConfig, devices } from '@playwright/test'

/**
 * Release gate: a small suite over the real production images (nginx + API + PostgreSQL) started by `ops/stack.sh up`.
 * One worker, because the specs share one server and its per-IP rate limits (raised by the stack script, never on a real deploy).
 *   E2E_BASE_URL   where the web container listens (default http://localhost:8088)
 *   PW_CHANNEL     "chrome" to use an installed Chrome instead of Playwright's bundled Chromium
 */
export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: false,
  workers: 1,
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : [['list']],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:8088',
    ...(process.env.PW_CHANNEL ? { channel: process.env.PW_CHANNEL } : {}),
    locale: 'tr-TR',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
})
