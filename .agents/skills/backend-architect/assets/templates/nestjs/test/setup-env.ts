// Loaded by jest (setupFiles) BEFORE any module, so ConfigModule validation sees a complete environment.
process.env.NODE_ENV = 'test';
process.env.DATABASE_URL ??= 'postgres://test:test@localhost:5432/test';
process.env.JWT_SECRET ??= 'test-secret-test-secret-test-secret-123456';
process.env.RATE_LIMIT_LIMIT = '10000';
