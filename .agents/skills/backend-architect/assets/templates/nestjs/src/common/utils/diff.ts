export type Changes = Record<string, { from: unknown; to: unknown }>;

/**
 * Field-level difference between two snapshots, for audit trails.
 * Housekeeping fields are ignored by default so "nothing changed" stays empty.
 */
export function computeChanges(
  before: Record<string, unknown>,
  after: Record<string, unknown>,
  ignore: string[] = ['updatedAt', 'updatedBy', 'version'],
): Changes {
  const changes: Changes = {};
  const keys = new Set([...Object.keys(before), ...Object.keys(after)]);
  for (const key of keys) {
    if (ignore.includes(key)) continue;
    if (JSON.stringify(before[key]) !== JSON.stringify(after[key])) {
      changes[key] = { from: before[key], to: after[key] };
    }
  }
  return changes;
}
