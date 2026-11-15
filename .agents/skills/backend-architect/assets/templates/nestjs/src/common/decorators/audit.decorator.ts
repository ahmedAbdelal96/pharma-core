import { SetMetadata } from '@nestjs/common';
import { AUDIT_KEY } from '../constants/metadata-keys';

export interface AuditOptions {
  /** Verb in past-tense-free dot notation: "product.create", "invoice.approve". */
  action: string;
  /** Entity type the action targets: "product". */
  entity: string;
  /** Route param that holds the entity id when the handler result has no `id`. Default "id". */
  idParam?: string;
  /** Also record failed attempts (use for security-sensitive actions). Default false. */
  onFailure?: boolean;
}

/**
 * Records WHO did WHAT to WHICH entity on success. For before/after field changes, call
 * AuditService.record() from the service instead (do not use both for the same action).
 */
export const Audit = (options: AuditOptions) => SetMetadata(AUDIT_KEY, options);
