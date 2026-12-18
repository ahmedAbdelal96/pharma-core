import { defineConfig, devices } from '@playwright/test'

if (!process.env.PHARMACORE_DISPOSABLE_DATABASE) {
  process.env.PHARMACORE_DISPOSABLE_DATABASE = 'true'
}

const apiPort = process.env.PHARMACORE_E2E_API_PORT ?? '5080'
const frontendPort = process.env.PHARMACORE_E2E_FRONTEND_PORT ?? '5173'
const apiCommand = process.env.PHARMACORE_E2E_API_COMMAND ?? `dotnet run --no-launch-profile --project ../backend/src/PharmaCore.Api/PharmaCore.Api.csproj -- --urls http://localhost:${apiPort}`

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
      // Never attach a real acceptance run to an already-running API. The
      // preflight must verify the process that this run started, not merely
      // the first process that happened to own the port.
      reuseExistingServer: false,
      timeout: 120_000,
      env: {
        ConnectionStrings__PharmaCore:
          process.env.ConnectionStrings__PharmaCore ??
          'Host=localhost;Port=5432;Database=pharmacore_test;Username=postgres;Password=PostgreSQL123',
        PHARMACORE_DISPOSABLE_DATABASE: 'true',
        ASPNETCORE_ENVIRONMENT: 'Testing',
        Frontend__Origin: `http://localhost:${frontendPort}`,
        Security__Csrf__AllowedOrigins__0: `http://localhost:${frontendPort}`,
      },
    },
    {
      command: `npm run dev -- --host localhost --port ${frontendPort}`,
      url: `http://localhost:${frontendPort}`,
      reuseExistingServer: false,
      timeout: 120_000,
      env: {
        VITE_API_PROXY_TARGET: `http://localhost:${apiPort}`,
      },
    },
  ],
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
})
