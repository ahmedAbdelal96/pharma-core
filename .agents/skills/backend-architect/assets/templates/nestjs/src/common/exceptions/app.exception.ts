import { HttpException, HttpStatus } from '@nestjs/common';
import { CommonErrorCode } from './error-codes';

/** One field-level problem, returned in `errors[]` of a problem response. */
export interface FieldError {
  field: string;
  code: string;
  message: string;
}

export interface AppExceptionOptions {
  /** Stable machine-readable code (see error-codes.ts and each module's *.errors.ts). */
  code: string;
  /** Developer-facing English message. Never put secrets or personal data in it. */
  message: string;
  status: HttpStatus;
  errors?: FieldError[];
  /** Safe, structured context for the client (ids, limits). Not returned for 5xx. */
  details?: Record<string, unknown>;
  cause?: unknown;
}

/**
 * Base class for every error WE throw on purpose. Services throw these; the global
 * AllExceptionsFilter turns them into an RFC 9457 problem response.
 */
export class AppException extends HttpException {
  readonly code: string;
  readonly errors?: FieldError[];
  readonly details?: Record<string, unknown>;

  constructor(options: AppExceptionOptions) {
    super({ code: options.code, message: options.message }, options.status, { cause: options.cause });
    this.code = options.code;
    this.errors = options.errors;
    this.details = options.details;
  }
}

/** 400 - the request is malformed or failed input validation. */
export class InvalidInputError extends AppException {
  constructor(errors: FieldError[], message = 'Request validation failed') {
    super({ code: CommonErrorCode.VALIDATION_FAILED, message, status: HttpStatus.BAD_REQUEST, errors });
  }
}

/** 401 - no valid credentials. */
export class UnauthorizedError extends AppException {
  constructor(message = 'Authentication is required') {
    super({ code: CommonErrorCode.UNAUTHENTICATED, message, status: HttpStatus.UNAUTHORIZED });
  }
}

/** 403 - authenticated but not allowed. Also used for "exists but not yours" when 404 would leak less. */
export class ForbiddenError extends AppException {
  constructor(message = 'You do not have permission to perform this action', code: string = CommonErrorCode.FORBIDDEN) {
    super({ code, message, status: HttpStatus.FORBIDDEN });
  }
}

/** 404 - the resource does not exist (or is hidden from this caller). */
export class NotFoundError extends AppException {
  constructor(entity: string, id?: string | number, code: string = CommonErrorCode.NOT_FOUND) {
    super({
      code,
      message: id === undefined ? `${entity} was not found` : `${entity} '${id}' was not found`,
      status: HttpStatus.NOT_FOUND,
      details: { entity, ...(id === undefined ? {} : { id }) },
    });
  }
}

/** 409 - the request conflicts with current state (duplicate, wrong state...). */
export class ConflictError extends AppException {
  constructor(message: string, code: string = CommonErrorCode.CONFLICT, details?: Record<string, unknown>) {
    super({ code, message, status: HttpStatus.CONFLICT, details });
  }
}

/** 409 - optimistic concurrency failure: the record changed since the client read it. */
export class VersionConflictError extends AppException {
  constructor(entity: string, id: string | number) {
    super({
      code: CommonErrorCode.VERSION_CONFLICT,
      message: `${entity} '${id}' was modified by someone else. Reload and retry`,
      status: HttpStatus.CONFLICT,
      details: { entity, id },
    });
  }
}

/** 422 - the request is well-formed but a business rule forbids it. */
export class BusinessRuleError extends AppException {
  constructor(message: string, code: string = CommonErrorCode.BUSINESS_RULE_VIOLATION, details?: Record<string, unknown>) {
    super({ code, message, status: HttpStatus.UNPROCESSABLE_ENTITY, details });
  }
}
