import { NestExpressApplication } from '@nestjs/platform-express';
import request from 'supertest';
import { __Name__Permission } from '../src/modules/__names-kebab__/__names-kebab__.permissions';
import { createTestApp } from './utils/test-app';

const BASE = '/api/v1/__names-kebab__';
const ALL = Object.values(__Name__Permission);

describe('__Names__ API (e2e)', () => {
  let app: NestExpressApplication;
  let tokenFor: (permissions: string[], userId?: string) => string;
  let audit: Array<{ action: string; entity: string; actorId?: string; changes?: unknown; outcome: string }>;

  beforeAll(async () => {
    ({ app, tokenFor, audit } = await createTestApp());
  });
  afterAll(async () => app.close());

  const http = () => request(app.getHttpServer());
  const auth = (permissions: string[] = ALL, userId?: string) => ({ Authorization: `Bearer ${tokenFor(permissions, userId)}` });

  it('rejects anonymous calls with a 401 problem response that carries a traceId', async () => {
    const res = await http().get(BASE).set('x-request-id', 'trace-abc-12345');
    expect(res.status).toBe(401);
    expect(res.headers['content-type']).toContain('application/problem+json');
    expect(res.body).toMatchObject({ status: 401, code: 'UNAUTHENTICATED', traceId: 'trace-abc-12345' });
    expect(res.headers['x-request-id']).toBe('trace-abc-12345');
  });

  it('forbids a caller without the required permission', async () => {
    const res = await http().get(BASE).set(auth([]));
    expect(res.status).toBe(403);
    expect(res.body.code).toBe('FORBIDDEN');
  });

  it('runs the full lifecycle with optimistic concurrency', async () => {
    const created = await http().post(BASE).set(auth()).send({ name: 'Alpha', code: 'ALPHA-1' });
    expect(created.status).toBe(201);
    expect(created.body.data).toMatchObject({ name: 'Alpha', status: 'draft', version: 1 });
    const id: string = created.body.data.id;

    const read = await http().get(`${BASE}/${id}`).set(auth());
    expect(read.body.data.code).toBe('ALPHA-1');

    const updated = await http().patch(`${BASE}/${id}`).set(auth()).send({ name: 'Alpha 2', version: 1 });
    expect(updated.status).toBe(200);
    expect(updated.body.data.version).toBe(2);

    const stale = await http().patch(`${BASE}/${id}`).set(auth()).send({ name: 'Late', version: 1 });
    expect(stale.status).toBe(409);
    expect(stale.body.code).toBe('VERSION_CONFLICT');

    const removed = await http().delete(`${BASE}/${id}`).set(auth());
    expect(removed.status).toBe(204);
    expect((await http().get(`${BASE}/${id}`).set(auth())).status).toBe(404);
  });

  it('audits who did what, with field-level changes on update', async () => {
    const actor = '22222222-2222-4222-8222-222222222222';
    const created = await http().post(BASE).set(auth(ALL, actor)).send({ name: 'Audited', code: 'AUD-1' });
    await http().patch(`${BASE}/${created.body.data.id}`).set(auth(ALL, actor)).send({ name: 'Audited 2', version: 1 });
    await new Promise((resolve) => setImmediate(resolve)); // decorator-based audit is fire-and-forget

    const create = audit.find((e) => e.action.endsWith('.create') && e.actorId === actor);
    const update = audit.find((e) => e.action.endsWith('.update') && e.actorId === actor);
    expect(create).toMatchObject({ outcome: 'success' });
    expect(update?.changes).toEqual({ name: { from: 'Audited', to: 'Audited 2' } });
  });

  it('returns field-level validation errors', async () => {
    const res = await http().post(BASE).set(auth()).send({ name: '', code: 'bad code' });
    expect(res.status).toBe(400);
    expect(res.body.code).toBe('VALIDATION_FAILED');
    expect(res.body.errors.map((e: { field: string }) => e.field).sort()).toEqual(['code', 'name']);
  });

  it('rejects unknown properties instead of silently accepting them (mass assignment)', async () => {
    const res = await http().post(BASE).set(auth()).send({ name: 'X', code: 'XX-1', isAdmin: true });
    expect(res.status).toBe(400);
  });

  it('returns 409 with the module code for a duplicate business key', async () => {
    await http().post(BASE).set(auth()).send({ name: 'One', code: 'DUP-1' });
    const res = await http().post(BASE).set(auth()).send({ name: 'Two', code: 'DUP-1' });
    expect(res.status).toBe(409);
    expect(res.body.code).toMatch(/_CODE_TAKEN$/);
  });

  it('lists with the standard envelope, pagination meta and a capped page size', async () => {
    const res = await http().get(`${BASE}?page=1&pageSize=2&sortBy=name&sortOrder=asc`).set(auth());
    expect(res.status).toBe(200);
    expect(Array.isArray(res.body.data)).toBe(true);
    expect(res.body.data.length).toBeLessThanOrEqual(2);
    expect(res.body.meta).toMatchObject({ page: 1, pageSize: 2 });

    const tooBig = await http().get(`${BASE}?pageSize=1000`).set(auth());
    expect(tooBig.status).toBe(400);
  });

  it('never executes a sort key that is not whitelisted', async () => {
    const res = await http().get(`${BASE}?sortBy=id;DROP TABLE users`).set(auth());
    expect(res.status).toBe(400);
  });

  it('exposes health endpoints without authentication and outside the API prefix', async () => {
    expect((await http().get('/health/live')).status).toBe(200);
    expect((await http().get('/health/ready')).status).toBe(200);
  });
});
