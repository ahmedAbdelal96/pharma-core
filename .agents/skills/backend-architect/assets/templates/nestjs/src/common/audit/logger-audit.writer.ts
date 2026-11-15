import { Injectable, Logger } from '@nestjs/common';
import { AuditWriter } from './audit.writer';
import { AuditEntry } from './audit.types';

@Injectable()
export class LoggerAuditWriter extends AuditWriter {
  private readonly logger = new Logger('Audit');

  async write(entry: AuditEntry): Promise<void> {
    this.logger.log(JSON.stringify({ audit: true, ...entry, occurredAt: entry.occurredAt.toISOString() }));
  }
}
