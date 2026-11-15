import { Injectable, Logger } from '@nestjs/common';
import { RequestContext } from '../context/request-context';
import { redactSensitive } from '../utils/redact';
import { AuditEntry, AuditInput } from './audit.types';
import { AuditWriter } from './audit.writer';

@Injectable()
export class AuditService {
  private readonly logger = new Logger('AuditService');

  constructor(private readonly writer: AuditWriter) {}

  /**
   * Records an audit entry, filling actor/tenant/request/ip from the request context.
   *
   * Default (best effort): a failure to write is logged and swallowed so an audit outage cannot break
   * user requests. For records that MUST NOT be lost (money, permissions), pass `{ strict: true }` and
   * call it inside the same database transaction as the change, so both commit or neither does.
   */
  async record(input: AuditInput, options: { strict?: boolean } = {}): Promise<void> {
    const ctx = RequestContext.get();
    const entry: AuditEntry = {
      outcome: 'success',
      actorId: ctx?.userId,
      tenantId: ctx?.tenantId,
      requestId: ctx?.requestId,
      ip: ctx?.ip,
      ...input,
      changes: input.changes ? redactSensitive(input.changes) : undefined,
      metadata: input.metadata ? redactSensitive(input.metadata) : undefined,
      occurredAt: new Date(),
    };
    try {
      await this.writer.write(entry);
    } catch (error) {
      this.logger.error(`Failed to write audit entry ${entry.action}: ${error instanceof Error ? error.message : String(error)}`);
      if (options.strict) throw error;
    }
  }
}
