import { Changes } from '../utils/diff';

/** One immutable fact: who did what to which entity, when, from where. */
export interface AuditEntry {
  /** "product.update" */
  action: string;
  /** "product" */
  entity: string;
  entityId?: string;
  actorId?: string;
  tenantId?: string;
  requestId?: string;
  ip?: string;
  outcome: 'success' | 'failure';
  /** Field-level before/after (already redacted). */
  changes?: Changes;
  /** Extra safe context: reason text, error code, counts. Never secrets or whole payloads. */
  metadata?: Record<string, unknown>;
  occurredAt: Date;
}

export type AuditInput = Omit<AuditEntry, 'occurredAt' | 'outcome' | 'actorId' | 'tenantId' | 'requestId' | 'ip'> &
  Partial<Pick<AuditEntry, 'outcome' | 'actorId' | 'tenantId' | 'requestId' | 'ip'>>;
