/**
 * Persisted shape of a __Name__. In a real project this is your ORM entity / table mapping.
 * Keep it free of HTTP concerns: controllers never return it directly (see the response DTO).
 *
 * Column conventions (see references/database-postgres.md):
 *  id uuid pk | created_at/updated_at timestamptz | created_by/updated_by | version int (optimistic lock)
 *  deleted_at timestamptz (soft delete, only if the business needs history)
 */
export const __NAME___STATUSES = ['draft', 'active', 'archived'] as const;
export type __Name__Status = (typeof __NAME___STATUSES)[number];

export interface __Name__ {
  id: string;
  name: string;
  /** Business key. Unique among non-deleted rows (partial unique index in the migration). */
  code: string;
  description: string | null;
  status: __Name__Status;
  /** Incremented on every update; clients send it back so concurrent edits are detected. */
  version: number;
  createdAt: Date;
  updatedAt: Date;
  createdBy: string;
  updatedBy: string;
  deletedAt: Date | null;
}
