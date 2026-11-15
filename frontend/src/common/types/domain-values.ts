/**
 * Domain value contracts for PharmaCore frontend.
 * Ensures consistent, type-safe handling of currency, quantities, batches, and dates.
 */

/** Canonical string representation of a decimal number (e.g. "125.50" or "0.00") */
export type DecimalString = string

/** Currency representation with exact decimal semantics (Zero Float Math) */
export interface MoneyValue {
  readonly amount: DecimalString
  readonly currency: string
}

/** Pharmacy pack breakdown: Box (علبة) + Units/Strips (شريط / قرص) */
export interface PackQuantity {
  /** Number of full boxes / packs */
  readonly boxes: number
  /** Remaining loose units / strips */
  readonly looseUnits: number
  /** Number of units / strips per box (معامل التجزئة) */
  readonly unitsPerBox: number
  /** Total units in smallest denominator (boxes * unitsPerBox + looseUnits) */
  readonly totalUnits: number
}

/** Expiry status categories according to FEFO clinical safety policy */
export type ExpiryStatus = 'expired' | 'near_expiry' | 'approaching' | 'safe' | 'invalid'

/** Batch and expiry date representation */
export interface BatchInfo {
  readonly batchNumber: string
  /** ISO date string or YYYY-MM format */
  readonly expiryDate: string
  readonly publicPrice?: MoneyValue | undefined
  readonly costPrice?: MoneyValue | undefined
  readonly quantity?: PackQuantity | undefined
}
