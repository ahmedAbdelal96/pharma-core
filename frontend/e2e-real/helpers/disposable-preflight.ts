import { expect, type APIRequestContext } from '@playwright/test'
import { validateDatabaseIdentity, type DatabaseIdentity } from '../../src/common/utils/database-identity'

export { validateDatabaseIdentity, type DatabaseIdentity }

/**
 * Verifies that the test suite is running against an explicitly designated disposable database.
 * Fails closed if:
 * 1. The local environment does not explicitly authorize disposable execution.
 * 2. The running API process is connected to a non-disposable, development, staging, production, or legacy database.
 * 3. The running API process cannot be reached or fails health check.
 */
export async function assertDisposableDatabasePreflight(request: APIRequestContext) {
  const isDisposableEnv =
    process.env.PHARMACORE_DISPOSABLE_DATABASE === 'true' ||
    process.env.PHARMACORE_ACCEPTANCE_DISPOSABLE_DB === 'true' ||
    process.env.PHARMACORE_TEST_CONNECTION_STRING?.includes('pharmacore_test') ||
    process.env.ConnectionStrings__PharmaCore?.includes('pharmacore_test')

  // If not running in a recognized disposable environment, fail-closed
  if (!isDisposableEnv) {
    throw new Error(
      'FAIL-CLOSED: Real acceptance tests must only execute against an explicitly designated disposable test database.\n' +
      'Please set PHARMACORE_DISPOSABLE_DATABASE="true" or point to a disposable test database.\n' +
      'See docs/testing/INVENTORY_REAL_ACCEPTANCE_ISOLATION.md for instructions.'
    )
  }

  const apiPort = process.env.PHARMACORE_E2E_API_PORT ?? '5080'

  // Preflight 1: check health endpoint backed by PostgreSQL DbContextCheck
  const healthRes = await request.get(`http://localhost:${apiPort}/health`)
  expect(healthRes.ok()).toBeTruthy()
  const healthText = await healthRes.text()
  expect(healthText.trim()).toBe('Healthy')

  // Preflight 2: query actual connected database identity from running API process
  const identityRes = await request.get(`http://localhost:${apiPort}/api/platform/database-identity`)
  if (!identityRes.ok()) {
    throw new Error(
      `FAIL-CLOSED: Failed to verify database identity from running API at http://localhost:${apiPort}/api/platform/database-identity (status ${identityRes.status()}).\n` +
      'Ensure the API process implements the database identity check.'
    )
  }

  const identity = (await identityRes.json()) as DatabaseIdentity
  const validation = validateDatabaseIdentity(identity)
  if (!validation.safe) {
    throw new Error(
      `FAIL-CLOSED: Connected API process is targeting an unsafe database!\n` +
      `Reason: ${validation.reason}\n` +
      `Reported Database: "${identity.databaseName}" (Provider: ${identity.databaseProvider})\n` +
      'Real acceptance tests are aborted to prevent data corruption or leakage in development, staging, or production databases.'
    )
  }
}
