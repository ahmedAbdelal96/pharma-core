import { describe, it, expect } from 'vitest'
import {
  compareExactQuantities,
  subtractExactQuantities,
  calculateProvisionalLineTotal,
  calculateProvisionalSubtotal,
  isValidPositiveQuantity,
} from './purchases-arithmetic'

describe('purchases-arithmetic', () => {
  describe('compareExactQuantities', () => {
    it('compares integers correctly', () => {
      expect(compareExactQuantities('5', '10')).toBe(-1)
      expect(compareExactQuantities('10', '5')).toBe(1)
      expect(compareExactQuantities('5', '5')).toBe(0)
    })

    it('compares fractions and decimals correctly without floating point drift', () => {
      expect(compareExactQuantities('1/3', '0.333333333333333333')).toBe(1)
      expect(compareExactQuantities('1/2', '0.5')).toBe(0)
      expect(compareExactQuantities('3/4', '0.75')).toBe(0)
      expect(compareExactQuantities('0.1', '0.2')).toBe(-1)
    })

    it('handles null or invalid strings', () => {
      expect(compareExactQuantities('abc', '5')).toBeNull()
      expect(compareExactQuantities('5', null)).toBeNull()
    })
  })

  describe('subtractExactQuantities', () => {
    it('subtracts integers and fractions', () => {
      expect(subtractExactQuantities('10', '3')).toBe('7')
      expect(subtractExactQuantities('1', '1/3')).toBe('2/3')
      expect(subtractExactQuantities('0.5', '0.2')).toBe('3/10')
      expect(subtractExactQuantities('5', '5')).toBe('0')
    })
  })

  describe('calculateProvisionalLineTotal', () => {
    it('calculates line total accurately', () => {
      expect(calculateProvisionalLineTotal('10', 25.5)).toBe(255)
      expect(calculateProvisionalLineTotal('3', 19.99)).toBe(59.97)
      expect(calculateProvisionalLineTotal('1/2', 100)).toBe(50)
      expect(calculateProvisionalLineTotal('0', 50)).toBe(0)
      expect(calculateProvisionalLineTotal('-1', 50)).toBe(0)
    })
  })

  describe('calculateProvisionalSubtotal', () => {
    it('sums lines correctly', () => {
      const lines = [
        { quantityText: '2', unitCost: 10.5 },
        { quantityText: '3', unitCost: 5.0 },
      ]
      expect(calculateProvisionalSubtotal(lines)).toBe(36)
    })
  })

  describe('isValidPositiveQuantity', () => {
    it('validates strictly positive quantities', () => {
      expect(isValidPositiveQuantity('1')).toBe(true)
      expect(isValidPositiveQuantity('0.5')).toBe(true)
      expect(isValidPositiveQuantity('2/3')).toBe(true)
      expect(isValidPositiveQuantity('0')).toBe(false)
      expect(isValidPositiveQuantity('-1')).toBe(false)
      expect(isValidPositiveQuantity('')).toBe(false)
      expect(isValidPositiveQuantity('xyz')).toBe(false)
    })
  })
})
