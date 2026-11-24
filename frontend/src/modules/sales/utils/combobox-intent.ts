export interface EnterIntentItem {
  readonly primaryIdentifier?: string | null
}

export type EnterIntent =
  | { kind: 'select'; index: number }
  | { kind: 'barcode'; value: string }
  | { kind: 'noop' }

/**
 * Enter is authoritative for an exact identifier. A highlighted search row
 * is only selected after the cashier deliberately moved the keyboard cursor;
 * stale async results must never win over a scanned value.
 */
export function resolveEnterIntent(
  query: string,
  items: readonly EnterIntentItem[],
  highlightedIndex: number,
  keyboardSelectionIntent: boolean
): EnterIntent {
  const value = query.trim()
  if (!value) return { kind: 'noop' }

  const exactIndexes = items
    .map((item, index) => ({ item, index }))
    .filter(({ item }) => item.primaryIdentifier?.trim().toLocaleLowerCase() === value.toLocaleLowerCase())
    .map(({ index }) => index)

  if (exactIndexes.length === 1) return { kind: 'select', index: exactIndexes[0] }
  if (keyboardSelectionIntent && highlightedIndex >= 0 && highlightedIndex < items.length) {
    return { kind: 'select', index: highlightedIndex }
  }

  // Scanner values are usually numeric or a compact code with a separator.
  // Both cases bypass whatever result was highlighted by an older request.
  const looksLikeScannedIdentifier = /^\d{6,}$/.test(value) || /^[A-Za-z0-9]+[_-][A-Za-z0-9_-]+$/.test(value)
  if (looksLikeScannedIdentifier || items.length !== 1) return { kind: 'barcode', value }
  return { kind: 'select', index: 0 }
}
