import { defineConfig, devices } from '@playwright/test'

/**
 * 畫面煙霧測試：需可連線 SQL Server／LocalDB（與 README `dotnet run` 相同）。
 * 手動：先於 `src/Crm.Web` 執行 `dotnet run`，再於此目錄 `npm test`（reuseExistingServer 會沿用已啟動站台）。
 */
export default defineConfig({
  testDir: '.',
  testMatch: '**/*.spec.ts',
  fullyParallel: false,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  workers: 1,
  reporter: process.env.CI ? 'github' : 'list',
  use: {
    baseURL: 'http://localhost:5006',
    trace: 'on-first-retry',
    screenshot: 'only-on-failure',
  },
  webServer: {
    command:
      'dotnet run --project "../../src/Crm.Web/Crm.Web.csproj" --urls "http://localhost:5006"',
    url: 'http://localhost:5006',
    reuseExistingServer: !process.env.CI,
    timeout: 120_000,
    stdout: 'pipe',
    stderr: 'pipe',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
})
