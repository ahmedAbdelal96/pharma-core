export interface DatabaseIdentity {
  databaseName: string
  databaseProvider: string
  isDisposableTestDatabase: boolean
  checkedAtUtc: string
}

/**
 * Validates whether a database name qualifies as a safe disposable test database.
 * Rejects dev, prod, staging, legacy, or non-test databases regardless of environment flags.
 */
export function validateDatabaseIdentity(identity: DatabaseIdentity): { safe: boolean; reason?: string } {
  const name = identity.databaseName.trim().toLowerCase()
  if (!name) {
    return { safe: false, reason: 'Database name is empty or missing from API response.' }
  }

  // Reject any database that resembles development, staging, production, or legacy
  if (name.includes('dev') || name.includes('prod') || name.includes('staging') || name.includes('legacy')) {
    return {
      safe: false,
      reason: `Connected database "${identity.databaseName}" indicates a non-disposable environment (contains dev, prod, staging, or legacy).`
    }
  }

  // Require explicit disposable test naming convention
  if (!identity.isDisposableTestDatabase && !name.endsWith('_test') && name !== 'pharmacore_test') {
    return {
      safe: false,
      reason: `Connected database "${identity.databaseName}" is not recognized as a designated disposable test database.`
    }
  }

  return { safe: true }
}
