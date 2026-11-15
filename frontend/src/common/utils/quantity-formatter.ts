import type { PackQuantity } from '../types/domain-values'

/**
 * Calculates the breakdown of full boxes and loose units/strips from total smallest units.
 * Safely guards against 0 or negative unitsPerBox.
 */
export function calculatePackQuantity(totalUnits: number, unitsPerBox: number = 1): PackQuantity {
  const safeUnitsPerBox = (!unitsPerBox || unitsPerBox <= 0 || isNaN(unitsPerBox)) ? 1 : Math.floor(unitsPerBox)
  const safeTotalUnits = (isNaN(totalUnits) || !isFinite(totalUnits)) ? 0 : Math.floor(totalUnits)

  if (safeUnitsPerBox <= 1) {
    return {
      boxes: safeTotalUnits,
      looseUnits: 0,
      unitsPerBox: 1,
      totalUnits: safeTotalUnits,
    }
  }

  const isNeg = safeTotalUnits < 0
  const absUnits = Math.abs(safeTotalUnits)
  const boxes = Math.floor(absUnits / safeUnitsPerBox)
  const looseUnits = absUnits % safeUnitsPerBox

  return {
    boxes: isNeg ? -boxes : boxes,
    looseUnits: isNeg ? -looseUnits : looseUnits,
    unitsPerBox: safeUnitsPerBox,
    totalUnits: safeTotalUnits,
  }
}

/**
 * Formats a pharmacy pack quantity into natural Arabic wording:
 * Examples:
 * - 0 units: "نفد من المخزن" or "0 علبة"
 * - 3 boxes, 0 loose: "3 علبة"
 * - 0 boxes, 2 loose: "2 شريط"
 * - 3 boxes, 2 loose: "3 علبة و 2 شريط"
 */
export function formatPackQuantity(
  totalUnitsOrPack: number | PackQuantity,
  unitsPerBox: number = 1,
  unitLabel: string = 'شريط',
  boxLabel: string = 'علبة'
): string {
  let pack: PackQuantity

  if (typeof totalUnitsOrPack === 'number') {
    pack = calculatePackQuantity(totalUnitsOrPack, unitsPerBox)
  } else {
    pack = totalUnitsOrPack
  }

  if (pack.totalUnits <= 0) {
    return `0 ${boxLabel}`
  }

  if (pack.unitsPerBox <= 1 || pack.looseUnits === 0) {
    return `${pack.boxes} ${boxLabel}`
  }

  if (pack.boxes === 0) {
    return `${pack.looseUnits} ${unitLabel}`
  }

  return `${pack.boxes} ${boxLabel} و ${pack.looseUnits} ${unitLabel}`
}
