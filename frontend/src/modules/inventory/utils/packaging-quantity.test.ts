import { describe, it, expect } from 'vitest'
import {
  parseExactQuantity,
  decomposePackaging,
  formatPharmacyQuantity,
  isValidPositiveQuantity,
  isValidNonNegativeQuantity,
} from './packaging-quantity'
import type { PackagingSnapshot } from '@/modules/products-catalog'

describe('packaging-quantity exact arithmetic', () => {
  const threeLevelPackaging: PackagingSnapshot = {
    productId: 'prod-1',
    definitionId: 'pack-1',
    versionNumber: 1,
    snapshotRule: 'EXACT',
    levels: [
      {
        id: 'l1',
        levelOrder: 1,
        unit: { id: 'u1', code: 'BOX', nameAr: 'علبة', lifecycle: 'Active', provenance: 'MODERN' },
        unitsPerReferenceUnit: '1',
        sellable: true,
        purchasable: true,
      },
      {
        id: 'l2',
        levelOrder: 2,
        unit: { id: 'u2', code: 'STRIP', nameAr: 'شريط', lifecycle: 'Active', provenance: 'MODERN' },
        unitsPerReferenceUnit: '3',
        sellable: true,
        purchasable: true,
      },
      {
        id: 'l3',
        levelOrder: 3,
        unit: { id: 'u3', code: 'TABLET', nameAr: 'قرص', lifecycle: 'Active', provenance: 'MODERN' },
        unitsPerReferenceUnit: '30',
        sellable: true,
        purchasable: true,
      },
    ],
  }

  it('parses fractions, integers, and invariant decimal strings correctly', () => {
    expect(parseExactQuantity('2/3')).toEqual({ numerator: 2n, denominator: 3n })
    expect(parseExactQuantity('-1/3')).toEqual({ numerator: -1n, denominator: 3n })
    expect(parseExactQuantity('5')).toEqual({ numerator: 5n, denominator: 1n })
    expect(parseExactQuantity('0.5')).toEqual({ numerator: 1n, denominator: 2n })
    expect(parseExactQuantity('0.333')).toEqual({ numerator: 333n, denominator: 1000n })
    expect(parseExactQuantity('0')).toEqual({ numerator: 0n, denominator: 1n })
    expect(parseExactQuantity('')).toBeNull()
  })

  it('decomposes 2/3 box with 3 strips per box into 2 strips', () => {
    // 2/3 box * 3 strips/box = 2 strips
    const res = decomposePackaging('2/3', threeLevelPackaging)
    expect(res).toBe('2 شريط')
  })

  it('decomposes 1/3 box with 3 strips per box into 1 strip', () => {
    // 1/3 box * 3 strips/box = 1 strip
    const res = decomposePackaging('1/3', threeLevelPackaging)
    expect(res).toBe('1 شريط')
  })

  it('decomposes 3 strips (1 box) into 1 box', () => {
    const res = decomposePackaging('1', threeLevelPackaging)
    expect(res).toBe('1 علبة')
  })

  it('decomposes 5/3 box (1 box and 2 strips)', () => {
    const res = decomposePackaging('5/3', threeLevelPackaging)
    expect(res).toBe('1 علبة و 2 شريط')
  })

  it('decomposes 1/30 box into 1 tablet', () => {
    const res = decomposePackaging('1/30', threeLevelPackaging)
    expect(res).toBe('1 قرص')
  })

  it('handles negative quantities safely', () => {
    const res = decomposePackaging('-1/3', threeLevelPackaging)
    expect(res).toBe('-1 شريط')
  })

  it('formats zero balance as 0 علبة', () => {
    const res = decomposePackaging('0', threeLevelPackaging)
    expect(res).toBe('0 علبة')
  })

  it('formatPharmacyQuantity prioritizes quantityDisplay when present', () => {
    const res = formatPharmacyQuantity({
      quantity: '2/3',
      quantityDisplay: '2 شريط حركة',
      packaging: threeLevelPackaging,
    })
    expect(res).toBe('2 شريط حركة')
  })

  it('formatPharmacyQuantity returns null for null or undefined quantity', () => {
    expect(formatPharmacyQuantity({ quantity: null })).toBeNull()
    expect(formatPharmacyQuantity({ quantity: undefined })).toBeNull()
  })

  it('validates exact positive quantities without JavaScript floating-point conversions', () => {
    expect(isValidPositiveQuantity('1')).toBe(true)
    expect(isValidPositiveQuantity('0.5')).toBe(true)
    expect(isValidPositiveQuantity('2/3')).toBe(true)
    expect(isValidPositiveQuantity('0.000000000000000001')).toBe(true) // 18 decimal places
    expect(isValidPositiveQuantity('0')).toBe(false)
    expect(isValidPositiveQuantity('-1')).toBe(false)
    expect(isValidPositiveQuantity('-2/3')).toBe(false)
    expect(isValidPositiveQuantity('abc')).toBe(false)
    expect(isValidPositiveQuantity('')).toBe(false)
    expect(isValidPositiveQuantity(null)).toBe(false)
    expect(isValidPositiveQuantity('0.0000000000000000001')).toBe(false) // 19 decimals (> 18)
  })

  it('validates exact non-negative quantities', () => {
    expect(isValidNonNegativeQuantity('0')).toBe(true)
    expect(isValidNonNegativeQuantity('0.0')).toBe(true)
    expect(isValidNonNegativeQuantity('1')).toBe(true)
    expect(isValidNonNegativeQuantity('-0.1')).toBe(false)
  })
})
