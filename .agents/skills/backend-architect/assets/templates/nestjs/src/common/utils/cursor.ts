import { InvalidInputError } from '../exceptions/app.exception';

/** Opaque cursor for keyset pagination: base64url(JSON). Clients must treat it as a black box. */
export function encodeCursor(payload: Record<string, string | number>): string {
  return Buffer.from(JSON.stringify(payload), 'utf8').toString('base64url');
}

export function decodeCursor(cursor: string): Record<string, string | number> {
  try {
    const parsed: unknown = JSON.parse(Buffer.from(cursor, 'base64url').toString('utf8'));
    if (parsed === null || typeof parsed !== 'object' || Array.isArray(parsed)) throw new Error('shape');
    return parsed as Record<string, string | number>;
  } catch {
    throw new InvalidInputError([{ field: 'cursor', code: 'invalid_cursor', message: 'cursor is malformed' }]);
  }
}
