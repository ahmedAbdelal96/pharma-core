/**
 * Stable, machine-readable error codes shared by every module.
 *
 * Rules:
 *  - A code is a contract with the frontend (it maps codes to translated messages). Never rename or reuse one.
 *  - Module-specific codes live in `<module>.errors.ts` and are prefixed with the module (e.g. PRODUCT_CODE_TAKEN).
 *  - `message` is for developers/logs (English); the UI translates by `code`.
 */
export const CommonErrorCode = {
  VALIDATION_FAILED: 'VALIDATION_FAILED',
  UNAUTHENTICATED: 'UNAUTHENTICATED',
  FORBIDDEN: 'FORBIDDEN',
  ENDPOINT_POLICY_MISSING: 'ENDPOINT_POLICY_MISSING',
  NOT_FOUND: 'NOT_FOUND',
  CONFLICT: 'CONFLICT',
  VERSION_CONFLICT: 'VERSION_CONFLICT',
  BUSINESS_RULE_VIOLATION: 'BUSINESS_RULE_VIOLATION',
  RATE_LIMITED: 'RATE_LIMITED',
  PAYLOAD_TOO_LARGE: 'PAYLOAD_TOO_LARGE',
  INTERNAL_ERROR: 'INTERNAL_ERROR',
  SERVICE_UNAVAILABLE: 'SERVICE_UNAVAILABLE',
} as const;

export type CommonErrorCode = (typeof CommonErrorCode)[keyof typeof CommonErrorCode];
