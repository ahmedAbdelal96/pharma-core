import { InvalidInputError } from '../exceptions/app.exception';

export interface SortSpec {
  /** The real column/field to sort by (taken from the whitelist, never from user input). */
  column: string;
  direction: 'asc' | 'desc';
}

/**
 * Maps the public `sortBy` value to a real column through a WHITELIST.
 * Never pass user input to ORDER BY directly: it is an injection vector and lets callers
 * sort by unindexed columns. Repositories must add a unique tie-breaker (e.g. id) after this,
 * otherwise pages can repeat or skip rows.
 */
export function resolveSort(
  requested: string | undefined,
  direction: 'asc' | 'desc',
  allowed: Readonly<Record<string, string>>,
  fallbackKey: string,
): SortSpec {
  const key = requested ?? fallbackKey;
  const column = Object.prototype.hasOwnProperty.call(allowed, key) ? allowed[key] : undefined;
  if (!column) {
    throw new InvalidInputError([
      { field: 'sortBy', code: 'invalid_sort', message: `sortBy must be one of: ${Object.keys(allowed).join(', ')}` },
    ]);
  }
  return { column, direction };
}
