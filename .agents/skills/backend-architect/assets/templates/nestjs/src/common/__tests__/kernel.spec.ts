import { ArgumentsHost, ForbiddenException, Logger } from '@nestjs/common';
import { HttpAdapterHost } from '@nestjs/core';
import { AllExceptionsFilter } from '../filters/all-exceptions.filter';
import { ConflictError, InvalidInputError } from '../exceptions/app.exception';
import { CursorPage, Page } from '../dto/pagination.dto';
import { flattenValidationErrors } from '../pipes/validation.pipe';
import { computeChanges } from '../utils/diff';
import { decodeCursor, encodeCursor } from '../utils/cursor';
import { redactSensitive } from '../utils/redact';
import { resolveSort } from '../utils/sort';

/** Runs the real filter against a fake HTTP adapter and returns what would be sent to the client. */
function runFilter(exception: unknown) {
  const sent: { body?: Record<string, unknown>; status?: number; headers: Record<string, string> } = { headers: {} };
  const adapter = {
    getRequestUrl: () => '/api/v1/things?token=secret',
    setHeader: (_res: unknown, name: string, value: string) => {
      sent.headers[name] = value;
    },
    reply: (_res: unknown, body: string, status: number) => {
      sent.body = JSON.parse(body) as Record<string, unknown>;
      sent.status = status;
    },
  };
  const host = { switchToHttp: () => ({ getRequest: () => ({}), getResponse: () => ({}) }) } as unknown as ArgumentsHost;
  new AllExceptionsFilter({ httpAdapter: adapter } as unknown as HttpAdapterHost).catch(exception, host);
  return sent;
}

describe('shared kernel', () => {
  beforeAll(() => Logger.overrideLogger(false));

  describe('AllExceptionsFilter', () => {
    it('keeps the code and message of expected errors and sends RFC 9457 media type', () => {
      const out = runFilter(new ConflictError('Code taken', 'THING_CODE_TAKEN', { field: 'code' }));
      expect(out.status).toBe(409);
      expect(out.headers['Content-Type']).toContain('application/problem+json');
      expect(out.body).toMatchObject({ code: 'THING_CODE_TAKEN', detail: 'Code taken', details: { field: 'code' } });
    });

    it('never leaks internals of unexpected errors and drops the query string from `instance`', () => {
      const out = runFilter(new Error('connection to 10.0.0.5:5432 refused, password=hunter2'));
      expect(out.status).toBe(500);
      expect(JSON.stringify(out.body)).not.toContain('hunter2');
      expect(JSON.stringify(out.body)).not.toContain('10.0.0.5');
      expect(out.body).toMatchObject({ code: 'INTERNAL_ERROR', instance: '/api/v1/things' });
    });

    it('maps PostgreSQL and Prisma driver errors to safe stable codes', () => {
      expect(runFilter({ driverError: { code: '23505', detail: 'Key (email)=(a@b.c) already exists.' } }).body).toMatchObject({
        status: 409,
        code: 'DUPLICATE_VALUE',
      });
      expect(JSON.stringify(runFilter({ driverError: { code: '23505', detail: 'Key (email)=(a@b.c)' } }).body)).not.toContain('a@b.c');
      expect(runFilter({ code: '40001' }).body).toMatchObject({ status: 409, code: 'CONCURRENT_UPDATE' });
      expect(runFilter({ code: 'P2002' }).body).toMatchObject({ status: 409, code: 'DUPLICATE_VALUE' });
    });

    it('maps framework HttpExceptions to the common codes', () => {
      expect(runFilter(new ForbiddenException()).body).toMatchObject({ status: 403, code: 'FORBIDDEN' });
    });
  });

  describe('pagination', () => {
    it('derives consistent offset meta', () => {
      expect(Page.from([1, 2], 45, { page: 3, pageSize: 20 }).meta).toEqual({
        page: 3, pageSize: 20, totalItems: 45, totalPages: 3, hasNext: false, hasPrevious: true,
      });
      expect(Page.from([], 0, { page: 1, pageSize: 20 }).meta.totalPages).toBe(1);
    });

    it('trims the extra keyset row and exposes an opaque next cursor', () => {
      const page = CursorPage.from([1, 2, 3], 2, (last) => encodeCursor({ id: last }));
      expect(page.items).toEqual([1, 2]);
      expect(page.meta.hasNext).toBe(true);
      expect(decodeCursor(page.meta.nextCursor as string)).toEqual({ id: 2 });
      expect(() => decodeCursor('not-a-cursor')).toThrow(InvalidInputError);
    });
  });

  describe('utilities', () => {
    it('only sorts by whitelisted keys', () => {
      expect(resolveSort('name', 'asc', { name: 'p.name' }, 'name')).toEqual({ column: 'p.name', direction: 'asc' });
      expect(() => resolveSort('password', 'asc', { name: 'p.name' }, 'name')).toThrow(InvalidInputError);
      expect(() => resolveSort('constructor', 'asc', { name: 'p.name' }, 'name')).toThrow(InvalidInputError);
    });

    it('redacts sensitive keys at any depth without mutating the input', () => {
      const input = { user: 'a', password: 'x', nested: { apiKey: 'k', list: [{ token: 't', ok: 1 }] } };
      const out = redactSensitive(input);
      expect(out).toEqual({ user: 'a', password: '[REDACTED]', nested: { apiKey: '[REDACTED]', list: [{ token: '[REDACTED]', ok: 1 }] } });
      expect(input.password).toBe('x');
    });

    it('computes field-level changes and ignores housekeeping fields', () => {
      expect(computeChanges({ a: 1, b: 2, version: 1 }, { a: 1, b: 3, version: 2 })).toEqual({ b: { from: 2, to: 3 } });
    });

    it('flattens nested validation errors into dotted field paths', () => {
      const errors = [{ property: 'items', children: [{ property: '0', children: [{ property: 'qty', constraints: { min: 'qty must be >= 1' } }] }] }];
      expect(flattenValidationErrors(errors as never)).toEqual([{ field: 'items.0.qty', code: 'min', message: 'qty must be >= 1' }]);
    });
  });
});
