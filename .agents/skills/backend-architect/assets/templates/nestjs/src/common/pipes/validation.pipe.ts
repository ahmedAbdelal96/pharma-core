import { ValidationPipe } from '@nestjs/common';
import { ValidationError as ClassValidatorError } from 'class-validator';
import { FieldError, InvalidInputError } from '../exceptions/app.exception';

/** Flattens class-validator's nested error tree into `[{ field: 'items.0.qty', code, message }]`. */
export function flattenValidationErrors(errors: ClassValidatorError[], parent = ''): FieldError[] {
  const result: FieldError[] = [];
  for (const error of errors) {
    const field = parent ? `${parent}.${error.property}` : error.property;
    if (error.constraints) {
      for (const [code, message] of Object.entries(error.constraints)) {
        result.push({ field, code, message });
      }
    }
    if (error.children?.length) {
      result.push(...flattenValidationErrors(error.children, field));
    }
  }
  return result;
}

/**
 * The single global validation policy:
 *  - whitelist + forbidNonWhitelisted: unknown properties are rejected (stops mass-assignment).
 *  - transform: payloads become DTO instances (needed for @Type, defaults and getters).
 *  - errors become an InvalidInputError so every client gets the same `errors[]` shape.
 */
export function createValidationPipe(): ValidationPipe {
  return new ValidationPipe({
    whitelist: true,
    forbidNonWhitelisted: true,
    transform: true,
    exceptionFactory: (errors: ClassValidatorError[]) => new InvalidInputError(flattenValidationErrors(errors)),
  });
}
