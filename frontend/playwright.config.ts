import { defineConfig } from '@playwright/test'
export default defineConfig({
  testDir: './tests/e2e',
  workers: 1,
  use: {
    baseURL: process.env.TEST_URL || 'https://localhost:5178',
    ignoreHTTPSErrors: true,
    channel: process.env.CHROME_CHANNEL || 'chrome',
    actionTimeout: 6000,
  },
})
