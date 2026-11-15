import { ArgumentsHost, Catch, ExceptionFilter, HttpException, HttpStatus, Logger } from '@nestjs/common';
import { HttpAdapterHost } from '@nestjs/core';
import { RequestContext } from '../context/request-context';
import { AppException, FieldError } from '../exceptions/app.exception';
import { CommonErrorCode } from '../exceptions/error-codes';

interface ProblemBody {
  type: string;
  title: string;
  status: number;
  code: string;
  detail: string;
  instance: string;
  traceId: string;
  timestamp: string;
  errors?: FieldError[];
  details?: Record<string, unknown>;
}

interface Mapped {
  status: number;
  code: string;
  detail: string;
  errors?: FieldError[];
  details?: Record<string, unknown>;
}

/** Database/driver error codes translated to safe client-facing problems (PostgreSQL SQLSTATE + Prisma). */
const DB_ERRORS: Record<string, Mapped> = {
  '23505': { status: 409, code: 'DUPLICATE_VALUE', detail: 'A record with the same unique value already exists' },
  '23503': { status: 409, code: 'REFERENCE_VIOLATION', detail: 'The operation conflicts with related records' },
  '23514': { status: 422, code: CommonErrorCode.BUSINESS_RULE_VIOLATION, detail: 'The data violates a business constraint' },
  '22P02': { status: 400, code: CommonErrorCode.VALIDATION_FAILED, detail: 'A value has an invalid format' },
  '22003': { status: 400, code: CommonErrorCode.VALIDATION_FAILED, detail: 'A numeric value is out of range' },
  '22001': { status: 400, code: CommonErrorCode.VALIDATION_FAILED, detail: 'A value is too long' },
  '40001': { status: 409, code: 'CONCURRENT_UPDATE', detail: 'The request conflicted with another one. Please retry' },
  '40P01': { status: 409, code: 'CONCURRENT_UPDATE', detail: 'The request conflicted with another one. Please retry' },
  '55P03': { status: 409, code: 'RESOURCE_LOCKED', detail: 'The resource is being modified. Please retry' },
  '57014': { status: 503, code: CommonErrorCode.SERVICE_UNAVAILABLE, detail: 'The request took too long. Please retry' },
  P2002: { status: 409, code: 'DUPLICATE_VALUE', detail: 'A record with the same unique value already exists' },
  P2003: { status: 409, code: 'REFERENCE_VIOLATION', detail: 'The operation conflicts with related records' },
  P2025: { status: 404, code: CommonErrorCode.NOT_FOUND, detail: 'The record was not found' },
};

const STATUS_CODES: Record<number, string> = {
  400: CommonErrorCode.VALIDATION_FAILED,
  401: CommonErrorCode.UNAUTHENTICATED,
  403: CommonErrorCode.FORBIDDEN,
  404: CommonErrorCode.NOT_FOUND,
  409: CommonErrorCode.CONFLICT,
  413: CommonErrorCode.PAYLOAD_TOO_LARGE,
  422: CommonErrorCode.BUSINESS_RULE_VIOLATION,
  429: CommonErrorCode.RATE_LIMITED,
};

/** Finds a driver error with a 5-char code on the error or its wrapped cause (TypeORM, pg, Prisma). */
function extractDbCode(error: unknown): string | undefined {
  const candidates = [error, (error as { driverError?: unknown })?.driverError, (error as { cause?: unknown })?.cause];
  for (const candidate of candidates) {
    const code = (candidate as { code?: unknown } | null | undefined)?.code;
    if (typeof code === 'string' && /^[0-9A-Z]{5}$/.test(code) && DB_ERRORS[code]) return code;
  }
  return undefined;
}

/**
 * The ONLY place that decides what an error looks like on the wire.
 *  - Expected errors (AppException) keep their code/message.
 *  - Framework/DB errors are mapped to stable codes.
 *  - Anything unknown becomes a generic 500: details are logged with the traceId, never returned.
 */
@Catch()
export class AllExceptionsFilter implements ExceptionFilter {
  private readonly logger = new Logger('ExceptionFilter');

  constructor(private readonly httpAdapterHost: HttpAdapterHost) {}

  catch(exception: unknown, host: ArgumentsHost): void {
    const { httpAdapter } = this.httpAdapterHost;
    const ctx = host.switchToHttp();
    const request = ctx.getRequest<unknown>();
    const response = ctx.getResponse<unknown>();

    const traceId = RequestContext.requestId() ?? 'unknown';
    const mapped = this.map(exception);
    const path = String(httpAdapter.getRequestUrl(request)).split('?')[0];

    if (mapped.status >= 500) {
      this.logger.error(
        JSON.stringify({ traceId, code: mapped.code, path, message: exception instanceof Error ? exception.message : String(exception) }),
        exception instanceof Error ? exception.stack : undefined,
      );
    } else {
      this.logger.warn(JSON.stringify({ traceId, status: mapped.status, code: mapped.code, path }));
    }

    const body: ProblemBody = {
      type: 'about:blank',
      title: HttpStatus[mapped.status]?.replace(/_/g, ' ') ?? 'Error',
      status: mapped.status,
      code: mapped.code,
      detail: mapped.status >= 500 ? `Unexpected error. Quote this reference when reporting: ${traceId}` : mapped.detail,
      instance: path,
      traceId,
      timestamp: new Date().toISOString(),
      ...(mapped.errors?.length ? { errors: mapped.errors } : {}),
      ...(mapped.details && mapped.status < 500 ? { details: mapped.details } : {}),
    };

    // The body is sent PRE-SERIALIZED on purpose: Nest's Express adapter forces `application/json` whenever it
    // is handed an object error body, which would silently drop the RFC 9457 media type set here.
    httpAdapter.setHeader(response, 'Content-Type', 'application/problem+json; charset=utf-8');
    httpAdapter.reply(response, JSON.stringify(body), mapped.status);
  }

  private map(exception: unknown): Mapped {
    if (exception instanceof AppException) {
      return {
        status: exception.getStatus(),
        code: exception.code,
        detail: exception.message,
        errors: exception.errors,
        details: exception.details,
      };
    }

    if (exception instanceof HttpException) {
      const status = exception.getStatus();
      const body = exception.getResponse();
      const raw = typeof body === 'string' ? body : (body as { message?: string | string[] }).message;
      const detail = Array.isArray(raw) ? raw.join('; ') : (raw ?? exception.message);
      return { status, code: STATUS_CODES[status] ?? CommonErrorCode.INTERNAL_ERROR, detail };
    }

    const dbCode = extractDbCode(exception);
    if (dbCode) return DB_ERRORS[dbCode];

    return { status: 500, code: CommonErrorCode.INTERNAL_ERROR, detail: 'Unexpected error' };
  }
}
