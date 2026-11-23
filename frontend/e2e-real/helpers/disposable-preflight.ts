import { expect, type APIRequestContext } from '@playwright/test'

/**
 * Verifies that the test suite is running against an explicitly designated disposable database.
 * Fails closed if the environment does not explicitly authorize disposable execution.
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

  // Preflight check against health endpoint backed by PostgreSQL DbContextCheck
  const apiPort = process.env.PHARMACORE_E2E_API_PORT ?? '5080'
  const res = await request.get(`http://localhost:${apiPort}/health`)
  expect(res.ok()).toBeTruthy()
  const text = await res.text()
  expect(text.trim()).toBe('Healthy')
}
