import { describe, expect, it } from 'vitest'
import { validateDatabaseIdentity, type DatabaseIdentity } from '../common/utils/database-identity'

describe('Disposable Database Preflight Isolation Rules', () => {
  it('accepts explicitly designated pharmacore_test database', () => {
    const identity: DatabaseIdentity = {
      databaseName: 'pharmacore_test',
      databaseProvider: 'Npgsql.EntityFrameworkCore.PostgreSQL',
      isDisposableTestDatabase: true,
      checkedAtUtc: new Date().toISOString()
    }
    const result = validateDatabaseIdentity(identity)
    expect(result.safe).toBe(true)
    expect(result.reason).toBeUndefined()
  })

  it('accepts custom disposable database with _test suffix', () => {
    const identity: DatabaseIdentity = {
      databaseName: 'pharmacy_isolated_e2e_test',
      databaseProvider: 'Npgsql.EntityFrameworkCore.PostgreSQL',
      isDisposableTestDatabase: true,
      checkedAtUtc: new Date().toISOString()
    }
    const result = validateDatabaseIdentity(identity)
    expect(result.safe).toBe(true)
  })

  it('rejects development database even if flag is set', () => {
    const identity: DatabaseIdentity = {
      databaseName: 'pharmacore_dev',
      databaseProvider: 'Npgsql.EntityFrameworkCore.PostgreSQL',
      isDisposableTestDatabase: false,
      checkedAtUtc: new Date().toISOString()
    }
    const result = validateDatabaseIdentity(identity)
    expect(result.safe).toBe(false)
    expect(result.reason).toContain('contains dev, prod, staging, or legacy')
  })

  it('rejects production database strictly', () => {
    const identity: DatabaseIdentity = {
      databaseName: 'pharmacore_production',
      databaseProvider: 'Npgsql.EntityFrameworkCore.PostgreSQL',
      isDisposableTestDatabase: false,
      checkedAtUtc: new Date().toISOString()
    }
    const result = validateDatabaseIdentity(identity)
    expect(result.safe).toBe(false)
    expect(result.reason).toContain('contains dev, prod, staging, or legacy')
  })

  it('rejects staging database strictly', () => {
    const identity: DatabaseIdentity = {
      databaseName: 'pharmacore_staging',
      databaseProvider: 'Npgsql.EntityFrameworkCore.PostgreSQL',
      isDisposableTestDatabase: false,
      checkedAtUtc: new Date().toISOString()
    }
    const result = validateDatabaseIdentity(identity)
    expect(result.safe).toBe(false)
    expect(result.reason).toContain('contains dev, prod, staging, or legacy')
  })

  it('rejects legacy restore database strictly', () => {
    const identity: DatabaseIdentity = {
      databaseName: 'legacy_pharmacy_db',
      databaseProvider: 'Npgsql.EntityFrameworkCore.PostgreSQL',
      isDisposableTestDatabase: false,
      checkedAtUtc: new Date().toISOString()
    }
    const result = validateDatabaseIdentity(identity)
    expect(result.safe).toBe(false)
    expect(result.reason).toContain('contains dev, prod, staging, or legacy')
  })

  it('rejects ambiguous database without _test suffix or flag', () => {
    const identity: DatabaseIdentity = {
      databaseName: 'my_temp_db',
      databaseProvider: 'Npgsql.EntityFrameworkCore.PostgreSQL',
      isDisposableTestDatabase: false,
      checkedAtUtc: new Date().toISOString()
    }
    const result = validateDatabaseIdentity(identity)
    expect(result.safe).toBe(false)
    expect(result.reason).toContain('is not recognized as a designated disposable test database')
  })

  it('fails closed on empty database name', () => {
    const identity: DatabaseIdentity = {
      databaseName: '',
      databaseProvider: 'Npgsql.EntityFrameworkCore.PostgreSQL',
      isDisposableTestDatabase: false,
      checkedAtUtc: new Date().toISOString()
    }
    const result = validateDatabaseIdentity(identity)
    expect(result.safe).toBe(false)
    expect(result.reason).toContain('empty or missing')
  })
})
