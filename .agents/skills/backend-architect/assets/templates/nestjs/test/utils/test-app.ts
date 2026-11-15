import { randomUUID } from 'node:crypto';
import { ConfigService } from '@nestjs/config';
import { NestExpressApplication } from '@nestjs/platform-express';
import { JwtService } from '@nestjs/jwt';
import { Test } from '@nestjs/testing';
import { AppModule } from '../../src/app.module';
import { AuditEntry } from '../../src/common/audit/audit.types';
import { AuditWriter } from '../../src/common/audit/audit.writer';
import { setupApp } from '../../src/common/bootstrap/setup-app';
import { Env } from '../../src/config/env.validation';

/** Collects audit entries in memory so tests can assert on them. */
class MemoryAuditWriter extends AuditWriter {
  readonly entries: AuditEntry[] = [];
  async write(entry: AuditEntry): Promise<void> {
    this.entries.push(entry);
  }
}

/** Boots the real application (same HTTP setup as main.ts) and hands out signed tokens for tests. */
export async function createTestApp(): Promise<{
  app: NestExpressApplication;
  tokenFor: (permissions: string[], userId?: string) => string;
  audit: AuditEntry[];
}> {
  const writer = new MemoryAuditWriter();
  const moduleRef = await Test.createTestingModule({ imports: [AppModule] })
    .overrideProvider(AuditWriter)
    .useValue(writer)
    .compile();
  const app = moduleRef.createNestApplication<NestExpressApplication>();
  setupApp(app, app.get<ConfigService<Env, true>>(ConfigService));
  await app.init();

  const jwt = app.get(JwtService);
  return {
    app,
    audit: writer.entries,
    tokenFor: (permissions, userId = randomUUID()) => jwt.sign({ sub: userId, permissions }),
  };
}
