# NestJS: stack notes, kernel map, ORM adapters, verified gotchas

Read this when the project is NestJS. The generic rules are in the other references; this file is how they land in Nest.

## Contents
1. Versions and what was verified
2. Bootstrapping a project
3. The kernel map (what each piece does and how it is wired)
4. Gotchas we hit (do not rediscover them)
5. Data access: transactions and ORM adapters
6. Config, logging, health, jobs, events
7. Testing setup
8. ESM projects (Nest 12)

---

## 1. Versions and what was verified
| Stack | Status |
|---|---|
| NestJS 11 + TypeScript 5.9 + Node 22 + Jest 30 + ts-jest | **Full suite verified** (unit + e2e + kernel specs: 28 tests passing) |
| NestJS 12 (ESM packages, Aug 2026) + TypeScript 6.0, CommonJS app | typecheck clean, runtime smoke passed (auth, CRUD, concurrency, validation, pagination, audit, health) |
| NestJS 12 ESM app (`"type": "module"`) | typecheck clean with `scaffold.py ... --esm` (adds `.js` import extensions) |

Facts to remember:
- **Nest 12 packages are ESM**; a CommonJS app keeps working through `require(esm)` on Node >= 20.19 / 22.12. **Jest cannot load them on Node < 24.9** (`ERR_REQUIRE_ASYNC_MODULE`): use Node 24.9+ or switch to Vitest + SWC (needed for decorator metadata). `nest new` offers CJS or ESM (ESM defaults to Vitest + oxlint).
- **TypeScript 6** changed defaults: `types` is empty unless listed (`"types": ["node","jest"]`), `moduleResolution: node` is gone: use `module`/`moduleResolution: nodenext`. TypeScript 7 (native compiler) is not supported by the Nest CLI yet: pin `typescript@~6.0` (or `~5.9` on Nest 10/11).
- Detect the project's Nest major and module system first (`scan_backend.py`) and follow it; do not upgrade unasked.

## 2. Bootstrapping a project
```
python scripts/scaffold.py init nestjs <dir> [--esm]      # kernel, config, test utils, docs, profile
# install the dependencies listed in package.additions.json, add its scripts
python scripts/scaffold.py module nestjs <dir> "Purchase Order"   # first module, auto-registered in app.module.ts
npm run typecheck && npm test && npm run test:e2e
```
Then: fill `.backend/profile.md`, replace the in-memory repository with the real one, add migrations, swap `AuditModule.forRoot({ writer })` for the DB writer, set real secrets (`.env` from `.env.example`).

## 3. The kernel map (`src/common`)
| File(s) | Responsibility |
|---|---|
| `exceptions/app.exception.ts`, `error-codes.ts` | typed errors with stable codes (`InvalidInputError`, `NotFoundError`, `ConflictError`, `VersionConflictError`, `BusinessRuleError`, `ForbiddenError`, `UnauthorizedError`) |
| `filters/all-exceptions.filter.ts` | the ONLY error mapper: problem+json, DB errors (PG SQLSTATE and Prisma codes), generic 500, one log line with traceId |
| `pipes/validation.pipe.ts` | global policy: whitelist, forbidNonWhitelisted, transform, field-level `errors[]` |
| `context/request-context*.ts` | AsyncLocalStorage request id/user/tenant/ip; `X-Request-Id` middleware |
| `guards/jwt-auth.guard.ts`, `permissions.guard.ts` | authenticate (pinned alg), authorize (**deny by default**, explicit `@Public/@Authenticated/@Permissions`) |
| `decorators/*` | `@Public @Authenticated @Permissions @CurrentUser @Audit @SkipEnvelope`, Swagger helpers `ApiStandardErrors ApiDataResponse ApiPaginatedResponse ApiCursorPaginatedResponse` |
| `interceptors/response-envelope.interceptor.ts` | `{ data }` / `{ data, meta }` for `Page`/`CursorPage` |
| `interceptors/http-logging.interceptor.ts` | one structured line per request (no query string), slow-request warning |
| `audit/*` | `AuditService`, `AuditWriter` (logger default, DB later), `@Audit` interceptor, `computeChanges`, redaction |
| `dto/pagination.dto.ts` | `PaginationQueryDto`, `CursorQueryDto`, `Page`, `CursorPage`, meta |
| `utils/sort.ts, cursor.ts, diff.ts, redact.ts` | sort whitelist, opaque cursor, change diff, secret masking |
| `bootstrap/setup-app.ts` | helmet, CORS allow-list, body limit, prefix + URI versioning, shutdown hooks, Swagger (off by default) |
| `health/health.controller.ts` | `/health/live`, `/health/ready` with pluggable `READINESS_CHECKS` |
| `config/env.validation.ts` | zod schema; app refuses to start on invalid env |

Wiring (`app.module.ts`): guards run **Throttler -> JwtAuth -> Permissions**; interceptors register **Logging, Envelope, Audit** (first = outermost, so audit sees the raw result before the envelope wraps it); filter and validation pipe are `APP_*` providers so e2e tests get exactly the production behavior; `setupApp(app, config)` is shared by `main.ts` and tests.

## 4. Gotchas we hit (do not rediscover them)
1. **Content type of errors.** Nest's Express adapter forces `application/json` whenever `reply()` receives an *object* error body, silently dropping `application/problem+json`. The filter sends the body **pre-serialized as a string**.
2. **Own `undefined` properties.** With `target >= ES2022` (`useDefineForClassFields`) every declared DTO field becomes an own property, so `{ ...dto }` contains `status: undefined`. A repository doing `Object.assign(row, patch)` then **wipes stored values**. Always drop `undefined` before patching (the template repository does and has a test).
3. **Pipes in e2e.** `app.useGlobalPipes()` in `main.ts` is not applied in tests; register the pipe as `APP_PIPE` (done) so tests cover validation.
4. **Interceptor order** is registration order, outermost first. Put audit innermost.
5. **`useBodyParser`** needs `NestExpressApplication`; the body limit is set once in `setupApp`.
6. **Health routes** are excluded from the global prefix and use `VERSION_NEUTRAL`.
7. **Behind a proxy** set `TRUST_PROXY=true` or rate limiting sees one IP (the proxy's).
8. **`ValidationPipe` + query DTOs**: numbers need `@Type(() => Number)` (explicit, not `enableImplicitConversion`, which hides bugs); getters like `offset` work because `transform: true` creates class instances.
9. **ts-jest `TS151002`** (isolatedModules hint) is a warning, harmless.
10. **Never** `synchronize: true`; never return entities; never put business rules in controllers (the audit script flags these).

## 5. Data access: transactions and ORM adapters
Services own transactions through one abstraction, repositories join the ambient transaction without it being passed around. Pattern (AsyncLocalStorage):
```ts
// common/database/transaction.ts  (TypeORM example)
const store = new AsyncLocalStorage<EntityManager>();

@Injectable()
export class TransactionRunner {
  constructor(private readonly dataSource: DataSource) {}
  run<T>(work: () => Promise<T>): Promise<T> {
    if (store.getStore()) return work();                       // already inside a transaction
    return this.dataSource.transaction((manager) => store.run(manager, work));
  }
  get manager(): EntityManager { return store.getStore() ?? this.dataSource.manager; }
}

// repository
@Injectable()
export class OrdersRepository {
  constructor(private readonly tx: TransactionRunner) {}
  private get orders() { return this.tx.manager.getRepository(OrderEntity); }
  findById(id: string, tenantId: string) { return this.orders.findOneBy({ id, tenantId }); }
}

// service
create(dto: CreateOrderDto, actorId: string) {
  return this.tx.run(async () => {
    const order = await this.orders.insert(...);
    await this.audit.record({ ... }, { strict: true });        // same transaction
    return order;
  });
}
```
- **Prisma**: `prisma.$transaction(async (db) => store.run(db, work))` and `get client() { return store.getStore() ?? this.prisma }`.
- **Drizzle**: `db.transaction(async (tx) => store.run(tx, work))`; repositories use `store.getStore() ?? db`.
- **Raw `pg`/Kysely/Knex**: same shape with a client/transaction object.
- Optimistic update = `UPDATE ... WHERE id=? AND version=? RETURNING *` (TypeORM: `createQueryBuilder().update().set({ version: () => 'version + 1', ... }).where(...).returning('*')`; Prisma: `updateMany({ where: { id, version }, data: { ..., version: { increment: 1 } } })` and check `count`).
- Map unique/FK violations to errors through the filter (already handles `23505`, `23503`, `P2002`, `P2003`); services add friendly pre-checks.
- Keep entities out of API signatures; map in the repository or with `from()` in the DTO.
- TypeORM: `migrations` folder + `migration:generate` output reviewed by hand; `synchronize: false`; `autoLoadEntities` per module; use `QueryBuilder` for list queries with the sort whitelist. Prisma: `migrate dev` locally, `migrate deploy` in CI/prod; raw SQL through `$queryRaw` tagged templates only. Drizzle: `drizzle-kit generate` + reviewed SQL.

## 6. Config, logging, health, jobs, events
- **Config**: `ConfigModule.forRoot({ isGlobal: true, validate: validateEnv })`; inject `ConfigService<Env, true>` and read with `{ infer: true }`; no `process.env` outside `config/` (the audit script flags it). Nest 12's config also accepts Standard Schema validators (zod works).
- **Logging**: replace the default logger with `nestjs-pino` (`LoggerModule.forRoot({ pinoHttp: { redact: ['req.headers.authorization','req.headers.cookie','*.password','*.token'], genReqId: (req) => req.id, autoLogging: { ignore: (req) => req.url.startsWith('/health') } } })`) and drop `HttpLoggingInterceptor`, or keep the interceptor with the Nest logger. JSON in production, pretty in development.
- **Health**: add a DB readiness check: `{ provide: READINESS_CHECKS, useValue: [async () => { await dataSource.query('SELECT 1'); }] }` (or Terminus indicators).
- **Jobs**: BullMQ via `@nestjs/bullmq`; processors are idempotent, with `attempts`, exponential `backoff`, `removeOnComplete`, a dead-letter handling; payload = ids. Scheduled work with `@nestjs/schedule` only behind a distributed lock when several instances run.
- **Events**: `@nestjs/event-emitter` for in-process decoupling (`order.approved` -> stock module); emit **after** the transaction commits (or use an outbox table).
- **Swagger**: the CLI plugin (`@nestjs/swagger` plugin in `nest-cli.json`) removes most `@ApiProperty` boilerplate; keep the shared decorators for envelopes and errors. Export `openapi.json` in CI.
- **Versioning**: URI versioning is configured in `setupApp`; add `@Controller({ path, version: '2' })` for breaking changes.

## 7. Testing setup
- Scaffolded: `jest.config.js`, `test/setup-env.ts`, `test/utils/test-app.ts` (real `AppModule` + `setupApp`, signed tokens, in-memory audit capture), per-module unit spec + e2e spec, kernel spec.
- Switch the e2e suite to a real PostgreSQL: start it with Testcontainers (`@testcontainers/postgresql`) in a Jest `globalSetup`, set `DATABASE_URL`, run migrations, truncate between tests.
- `npm run test` (unit) and `npm run test:e2e` as separate CI steps; add `--runInBand` for e2e if tests share a database.

## 8. ESM projects (Nest 12)
- `package.json` `"type": "module"`, `tsconfig` `module/moduleResolution: nodenext`; relative imports need extensions: generate with `--esm` (adds `.js`, and `/index.js` for folders).
- Use Vitest + `unplugin-swc` (decorator metadata) for tests; the spec files avoid `jest.fn`, so they port unchanged (switch `types` to `vitest/globals`).
- `__dirname`/`require` do not exist: use `import.meta.url` helpers where needed.
