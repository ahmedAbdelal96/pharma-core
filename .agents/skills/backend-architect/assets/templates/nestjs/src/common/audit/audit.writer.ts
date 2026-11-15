import { AuditEntry } from './audit.types';

/**
 * Where audit entries go. The default writes structured log lines so a new project works on day one.
 * Replace with a database-backed writer (append-only `audit_logs` table) before production:
 * see references/errors-logging-audit.md for the table and the writer.
 */
export abstract class AuditWriter {
  abstract write(entry: AuditEntry): Promise<void>;
}
