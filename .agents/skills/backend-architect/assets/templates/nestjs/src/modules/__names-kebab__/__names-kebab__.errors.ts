/**
 * Error codes owned by this module. Stable contract with the frontend: never rename or reuse.
 * Prefix = module name, so codes stay globally unique.
 */
export const __Name__ErrorCode = {
  CODE_TAKEN: '__NAME___CODE_TAKEN',
  NOT_EDITABLE: '__NAME___NOT_EDITABLE',
  ALREADY_ARCHIVED: '__NAME___ALREADY_ARCHIVED',
} as const;
