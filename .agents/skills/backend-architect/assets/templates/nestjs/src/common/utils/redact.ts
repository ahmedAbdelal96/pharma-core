const DEFAULT_SENSITIVE_KEYS = [
  'password', 'passwordhash', 'token', 'accesstoken', 'refreshtoken', 'secret', 'apikey',
  'authorization', 'cardnumber', 'cvv', 'otp', 'pin', 'ssn',
];

const MASK = '[REDACTED]';

/**
 * Deep-copies `value`, masking any property whose name looks sensitive.
 * Use before logging or auditing request/entity data. Depth-limited to stay cheap and cycle-safe.
 */
export function redactSensitive<T>(value: T, extraKeys: string[] = [], depth = 6): T {
  const sensitive = new Set([...DEFAULT_SENSITIVE_KEYS, ...extraKeys.map((k) => k.toLowerCase())]);
  const walk = (input: unknown, level: number): unknown => {
    if (input === null || typeof input !== 'object') return input;
    if (input instanceof Date) return input;
    if (level <= 0) return '[MAX_DEPTH]';
    if (Array.isArray(input)) return input.map((item) => walk(item, level - 1));
    const out: Record<string, unknown> = {};
    for (const [key, val] of Object.entries(input as Record<string, unknown>)) {
      out[key] = sensitive.has(key.toLowerCase()) ? MASK : walk(val, level - 1);
    }
    return out;
  };
  return walk(value, depth) as T;
}
