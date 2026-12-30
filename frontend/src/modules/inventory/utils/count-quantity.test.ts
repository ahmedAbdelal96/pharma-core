import { describe, expect, it } from 'vitest'
import type { StockCountUnit } from '../types/inventory.types'
import {
  componentsToReferenceQuantity,
  formatQuantityText,
  formatReferenceQuantity,
  fractionToText,
  isValidCountComponentText,
  referenceQuantityToComponents,
} from './count-quantity'

const boxStripTablet: StockCountUnit[] = [
  { unitDefinitionId: 'box', unitNameAr: 'علبة', levelOrder: 1, unitsPerReferenceUnit: '1' },
  { unitDefinitionId: 'strip', unitNameAr: 'شريط', levelOrder: 2, unitsPerReferenceUnit: '3' },
  { unitDefinitionId: 'tablet', unitNameAr: 'قرص', levelOrder: 3, unitsPerReferenceUnit: '30' },
]

const jarTablet: StockCountUnit[] = [
  { unitDefinitionId: 'jar', unitNameAr: 'برطمان', levelOrder: 1, unitsPerReferenceUnit: '1' },
  { unitDefinitionId: 'tablet', unitNameAr: 'قرص', levelOrder: 2, unitsPerReferenceUnit: '100' },
]

describe('count-quantity exact natural units', () => {
  it('sums boxes, strips and tablets exactly in reference units', () => {
    const total = componentsToReferenceQuantity(
      [
        { unitDefinitionId: 'box', quantityText: '3' },
        { unitDefinitionId: 'strip', quantityText: '2' },
        { unitDefinitionId: 'tablet', quantityText: '4' },
      ],
      boxStripTablet
    )
    // 3 + 2/3 + 4/30 = 19/5
    expect(total && fractionToText(total)).toBe('19/5')
    expect(total && formatReferenceQuantity(total, boxStripTablet)).toBe('3 علبة و 2 شريط و 4 قرص')
  })

  it('decomposes expected stock into editable natural components', () => {
    expect(referenceQuantityToComponents('6', boxStripTablet)).toEqual([
      { unitDefinitionId: 'box', quantityText: '6' },
      { unitDefinitionId: 'strip', quantityText: '0' },
      { unitDefinitionId: 'tablet', quantityText: '0' },
    ])
    // 0.9 jar = 90 tablets, never a floating 0.9 jar on the shelf
    expect(referenceQuantityToComponents('9/10', jarTablet)).toEqual([
      { unitDefinitionId: 'jar', quantityText: '0' },
      { unitDefinitionId: 'tablet', quantityText: '90' },
    ])
    expect(formatQuantityText('9/10', jarTablet)).toBe('90 قرص')
  })

  it('keeps zero and partial smallest-unit remainders exact', () => {
    expect(formatQuantityText('0', boxStripTablet)).toBe('0 علبة')
    expect(referenceQuantityToComponents('1/90', boxStripTablet)).toEqual([
      { unitDefinitionId: 'box', quantityText: '0' },
      { unitDefinitionId: 'strip', quantityText: '0' },
      { unitDefinitionId: 'tablet', quantityText: '1/3' },
    ])
    const total = componentsToReferenceQuantity(
      [{ unitDefinitionId: 'tablet', quantityText: '1/3' }],
      boxStripTablet
    )
    expect(total && fractionToText(total)).toBe('1/90')
  })

  it('treats empty components as zero and rejects negative or junk text', () => {
    const total = componentsToReferenceQuantity(
      [
        { unitDefinitionId: 'box', quantityText: '' },
        { unitDefinitionId: 'strip', quantityText: '0' },
      ],
      boxStripTablet
    )
    expect(total && fractionToText(total)).toBe('0')
    expect(isValidCountComponentText('')).toBe(true)
    expect(isValidCountComponentText('0')).toBe(true)
    expect(isValidCountComponentText('12')).toBe(true)
    expect(isValidCountComponentText('-1')).toBe(false)
    expect(isValidCountComponentText('اتنين')).toBe(false)
  })
})
