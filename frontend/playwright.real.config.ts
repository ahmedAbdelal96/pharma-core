import { defineConfig, devices } from '@playwright/test'

const apiPort = process.env.PHARMACORE_E2E_API_PORT ?? '5080'
const frontendPort = process.env.PHARMACORE_E2E_FRONTEND_PORT ?? '5173'
const apiCommand = process.env.PHARMACORE_E2E_API_COMMAND ?? `dotnet run --project ../backend/src/PharmaCore.Api/PharmaCore.Api.csproj --launch-profile http --urls http://localhost:${apiPort}`

export default defineConfig({
  testDir: './e2e-real',
  fullyParallel: false,
  workers: 1,
  forbidOnly: true,
  retries: 0,
  reporter: 'list',
  use: {
    baseURL: `http://localhost:${frontendPort}`,
    trace: 'on-first-retry',
  },
  webServer: [
    {
      command: apiCommand,
      url: `http://127.0.0.1:${apiPort}/health`,
      reuseExistingServer: true,
      timeout: 120_000,
    },
    {
      command: `npm run dev -- --host localhost --port ${frontendPort}`,
      url: `http://localhost:${frontendPort}`,
      reuseExistingServer: false,
      timeout: 120_000,
    },
  ],
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
})
