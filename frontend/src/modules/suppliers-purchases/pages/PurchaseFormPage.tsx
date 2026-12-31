import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom'
import { AlertCircle, AlertTriangle, ArrowRight, CalendarClock, PauseCircle, Plus, Save, Trash2 } from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import { Button, Combobox, FormField, GlobalBarcodeScannerCapture, Input, MoneyDisplay, type ComboboxOption } from '@/common/components'
import { useInventoryStores, type InventoryShortageItem } from '@/modules/inventory'
import { QuickProductDialog, type QuickProductCreated } from '@/modules/products-catalog'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { purchasesApi, suppliersApi } from '../services/purchases.api'
import { useDeleteHeldPurchase, useHoldPurchase, usePurchase, usePurchases, useSavePurchase, useSupplier, useUpdatePostedPurchase, useUpdatePurchase } from '../hooks/usePurchases'
import type { PurchasePaymentMode, SavePurchaseLineRequest, SavePurchaseRequest, SupplierProductLookupItem, SupplierProductLookupUnit } from '../types/purchases.types'
import {
  addExact,
  compareExact,
  dividePriceText,
  exceedsPayableLimit,
  isValidDiscountPercentText,
  isValidMoneyText,
  isValidNonNegativeQuantity,
  isValidPositiveQuantity,
  netUnitPriceText,
  payableLineTotalText,
  purchaseTotalsText,
  supplierBalanceAfterText,
} from '../utils/purchases-arithmetic'

interface EditableLine {
  key: string
  id?: string
  catalogProductId: string
  productName: string
  unitDefinitionId: string
  unitName: string
  isExpiryTracked: boolean
  quantityText: string
  bonusQuantityText: string
  expiryDate: string
  batchReference: string
  publicPrice: string
  discountPercent: string
}

interface EntryState {
  productId: string | null
  productName: string
  isExpiryTracked: boolean
  units: SupplierProductLookupUnit[]
  unitDefinitionId: string
  quantityText: string
  bonusQuantityText: string
  expiryDate: string
  batchReference: string
  publicPrice: string
  discountPercent: string
}

const emptyEntry: EntryState = { productId: null, productName: '', isExpiryTracked: false, units: [], unitDefinitionId: '', quantityText: '1', bonusQuantityText: '', expiryDate: '', batchReference: '', publicPrice: '', discountPercent: '' }
let lineCounter = 0
const nextKey = () => `line-${++lineCounter}`

const paymentOptions = [
  { value: 'Credit', label: 'آجل — تتسجل على حساب المورد' },
  { value: 'Cash', label: 'كاش — مدفوعة بالكامل دلوقتي' },
  { value: 'Partial', label: 'جزء كاش والباقي آجل' },
]

export function PurchaseFormPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const location = useLocation()
  const shortagePreset = (location.state as { shortage?: InventoryShortageItem } | null)?.shortage
  const [sessionKey] = useState(() => `purch-${Date.now()}-${Math.random().toString(36).slice(2, 9)}`)

  const [supplierId, setSupplierId] = useState<string | null>(null)
  const [supplierLabel, setSupplierLabel] = useState('')
  const [storeLocationId, setStoreLocationId] = useState('')
  const [supplierInvoiceNumber, setSupplierInvoiceNumber] = useState('')
  const [invoiceDate, setInvoiceDate] = useState('')
  const [notes, setNotes] = useState('')
  const [paymentMode, setPaymentMode] = useState<PurchasePaymentMode>('Credit')
  const [paidAmount, setPaidAmount] = useState('')
  const [lines, setLines] = useState<EditableLine[]>([])
  const [entry, setEntry] = useState<EntryState>(emptyEntry)
  const [problems, setProblems] = useState<string[]>([])
  const [notice, setNotice] = useState('')
  const [quickAddOpen, setQuickAddOpen] = useState(false)
  const [lastProductSearch, setLastProductSearch] = useState('')
  const [lookupBalance, setLookupBalance] = useState<string | null>(null)
  const [lookupLimit, setLookupLimit] = useState<string | null>(null)
  const [hydratedId, setHydratedId] = useState<string>()
  const lookupCache = useRef(new Map<string, SupplierProductLookupItem>())
  const productSearchRef = useRef<HTMLDivElement>(null)
  const supplierSearchRef = useRef<HTMLDivElement>(null)
  // Scans captured before a supplier is chosen (or while an expiry entry is
  // unfinished) are kept here and applied in order once they can be.
  const pendingScansRef = useRef<string[]>([])
  const processingPendingScanRef = useRef(false)
  const [pendingScanTick, setPendingScanTick] = useState(0)
  const supplierIdRef = useRef<string | null>(null)
  const entryRef = useRef<EntryState>(emptyEntry)
  const linesRef = useRef<EditableLine[]>([])
  supplierIdRef.current = supplierId
  entryRef.current = entry
  linesRef.current = lines

  const { data: storesData } = useInventoryStores({ page: 1, pageSize: 50 })
  const { data: existing, isLoading: isLoadingExisting } = usePurchase(id)
  const { data: supplierDetail } = useSupplier(supplierId ?? undefined)
  const { data: heldData } = usePurchases({ page: 1, pageSize: 1, status: 'Held' })
  const { data: currentUser } = useCurrentUser()
  const pharmacyTime = usePharmacyTime()
  const saveMutation = useSavePurchase()
  const holdMutation = useHoldPurchase()
  const updatePostedMutation = useUpdatePostedPurchase()
  const legacyUpdateMutation = useUpdatePurchase()
  const deleteHeldMutation = useDeleteHeldPurchase()
  const isPending = saveMutation.isPending || holdMutation.isPending || updatePostedMutation.isPending || legacyUpdateMutation.isPending

  const mode: 'new' | 'held' | 'posted' | 'legacy' = !id ? 'new' : existing?.status === 'Held' ? 'held' : existing?.status === 'Posted' ? 'posted' : 'legacy'
  const canEditPosted = (currentUser?.permissions ?? []).includes('purchases.edit')
  const postedReadOnly = mode === 'posted' && !canEditPosted

  const focusProductSearch = useCallback(() => {
    window.setTimeout(() => productSearchRef.current?.querySelector<HTMLButtonElement>('button[role="combobox"]')?.focus(), 60)
  }, [])

  // تاريخ الفاتورة الافتراضي هو تاريخ شغل الصيدلية من الخادم (Africa/Cairo)،
  // مش تاريخ جهاز الموظف ولا UTC؛ الموظف يقدر يغيّره لو فاتورة المورد بتاريخ تاني.
  useEffect(() => {
    if (!id && !invoiceDate && pharmacyTime.data?.businessDate) setInvoiceDate(pharmacyTime.data.businessDate)
  }, [id, invoiceDate, pharmacyTime.data?.businessDate])

  useEffect(() => {
    if (!storeLocationId && storesData?.items.length) {
      const active = storesData.items.find((store) => store.lifecycle === 'Active') ?? storesData.items[0]
      if (active) setStoreLocationId(active.id)
    }
  }, [storesData, storeLocationId])

  useEffect(() => {
    if (!shortagePreset || id) return
    setSupplierId(shortagePreset.preferredSupplierId ?? null)
    setStoreLocationId(shortagePreset.storeId)
    setNotes(`من النواقص: ${shortagePreset.productNameAr}`)
    setEntry({ ...emptyEntry, productId: shortagePreset.productId, productName: shortagePreset.productNameAr, unitDefinitionId: shortagePreset.unitDefinitionId, quantityText: shortagePreset.suggestedQuantityText || shortagePreset.remainingQuantityText || shortagePreset.requestedQuantityText || '1' })
  }, [shortagePreset, id])

  useEffect(() => {
    if (!existing || hydratedId === existing.id) return
    setHydratedId(existing.id)
    setSupplierId(existing.supplierId)
    setSupplierLabel(existing.supplierNameAr ?? '')
    setStoreLocationId(existing.storeLocationId)
    setSupplierInvoiceNumber(existing.supplierInvoiceNumber ?? existing.invoiceNumber ?? '')
    setInvoiceDate(existing.invoiceDate)
    setNotes(existing.notes ?? '')
    setPaymentMode(existing.paymentMode ?? 'Credit')
    setPaidAmount(existing.paidAmount ?? '')
    setLines(existing.lines.map((line) => ({
      key: line.id,
      id: line.id,
      catalogProductId: line.catalogProductId,
      productName: line.productNameAr ?? `صنف ${line.lineNumber}`,
      unitDefinitionId: line.unitDefinitionId,
      unitName: line.unitNameAr ?? 'وحدة',
      isExpiryTracked: line.isExpiryTracked ?? false,
      quantityText: line.quantityText,
      bonusQuantityText: line.bonusQuantityText ?? '',
      expiryDate: line.expiryDate ?? '',
      batchReference: line.batchReference ?? '',
      publicPrice: line.publicPrice ?? line.unitCostText ?? String(line.unitCost),
      discountPercent: line.discountPercent ?? '0',
    })))
  }, [existing, hydratedId])

  const balanceBefore = lookupBalance ?? supplierDetail?.payableBalance ?? supplierDetail?.currentPayableBalance ?? null
  const maxPayableLimit = lookupLimit ?? supplierDetail?.maxPayableLimit ?? null
  const totals = useMemo(() => purchaseTotalsText(lines), [lines])
  const paidNow = paymentMode === 'Cash' ? totals.payableTotal : paymentMode === 'Partial' ? paidAmount.trim() || '0' : '0'
  const balanceAfter = balanceBefore !== null ? supplierBalanceAfterText(balanceBefore, totals.payableTotal, isValidMoneyText(paidNow, { allowZero: true }) ? paidNow : '0') : null
  const overLimit = balanceAfter !== null && exceedsPayableLimit(balanceAfter, maxPayableLimit)
  const heldCount = heldData?.totalCount ?? 0

  const searchSuppliers = useCallback(async (query: string): Promise<readonly ComboboxOption[]> => {
    const result = await suppliersApi.query({ page: 1, pageSize: 20, search: query.trim() || undefined, lifecycle: 'Active' })
    return result.items.map((supplier) => ({ value: supplier.id, label: supplier.nameAr, description: [supplier.code, supplier.phone].filter(Boolean).join(' • ') }))
  }, [])

  const searchProducts = useCallback(async (query: string): Promise<readonly ComboboxOption[]> => {
    setLastProductSearch(query.trim())
    if (!supplierId) return []
    const result = await purchasesApi.supplierProductLookup(supplierId, query)
    if (result.supplierBalance != null) setLookupBalance(result.supplierBalance)
    if (result.maxPayableLimit !== undefined) setLookupLimit(result.maxPayableLimit)
    for (const item of result.items) lookupCache.current.set(item.catalogProductId, item)
    return result.items.slice(0, 20).map((item) => ({
      value: item.catalogProductId,
      label: item.nameAr,
      description: [item.barcode, item.publicPrice ? `سعر الجمهور ${item.publicPrice}` : null, item.lastDiscountPercent ? `آخر خصم ${item.lastDiscountPercent}%` : null].filter(Boolean).join(' • '),
      badge: item.isExpiryTracked ? 'صلاحية' : undefined,
    }))
  }, [supplierId])

  const entryFromLookupItem = useCallback((item: SupplierProductLookupItem): EntryState => {
    const units = item.units?.length ? [...item.units] : item.unitDefinitionId ? [{ unitDefinitionId: item.unitDefinitionId, unitNameAr: item.unitNameAr ?? 'وحدة', unitsPerReferenceUnit: '1', publicPrice: item.publicPrice }] : []
    const baseUnit = units[0]
    return {
      productId: item.catalogProductId,
      productName: item.nameAr,
      isExpiryTracked: item.isExpiryTracked,
      units,
      unitDefinitionId: baseUnit?.unitDefinitionId ?? '',
      quantityText: '1',
      bonusQuantityText: '',
      expiryDate: '',
      batchReference: '',
      publicPrice: baseUnit?.publicPrice ?? item.publicPrice ?? '',
      discountPercent: item.lastDiscountPercent ?? '0',
    }
  }, [])

  const applyLookupItem = useCallback((item: SupplierProductLookupItem) => {
    setEntry(entryFromLookupItem(item))
  }, [entryFromLookupItem])

  const selectProduct = (productId: string | null) => {
    if (!productId) { setEntry(emptyEntry); return }
    const item = lookupCache.current.get(productId)
    if (item) applyLookupItem(item)
  }

  const changeEntryUnit = (unitDefinitionId: string | null) => {
    if (!unitDefinitionId) return
    const unit = entry.units.find((candidate) => candidate.unitDefinitionId === unitDefinitionId)
    const baseUnit = entry.units[0]
    const publicPrice = unit?.publicPrice ?? (baseUnit?.publicPrice && unit ? dividePriceText(baseUnit.publicPrice, unit.unitsPerReferenceUnit) ?? entry.publicPrice : entry.publicPrice)
    setEntry((current) => ({ ...current, unitDefinitionId, publicPrice }))
  }

  const entryProblems = (candidate: EntryState): string[] => {
    const found: string[] = []
    if (!candidate.productId) return found
    if (!candidate.unitDefinitionId) found.push(`اختار وحدة شراء «${candidate.productName}».`)
    if (!isValidPositiveQuantity(candidate.quantityText)) found.push(`اكتب كمية صحيحة لصنف «${candidate.productName}».`)
    if (candidate.bonusQuantityText.trim() && !isValidNonNegativeQuantity(candidate.bonusQuantityText)) found.push(`كمية بونص «${candidate.productName}» مش صحيحة.`)
    if (candidate.isExpiryTracked && !candidate.expiryDate) found.push(`ناقص تاريخ صلاحية «${candidate.productName}» — الصنف ده بيتلاحق بالصلاحية.`)
    if (!isValidMoneyText(candidate.publicPrice)) found.push(`اكتب سعر جمهور «${candidate.productName}».`)
    if (!isValidDiscountPercentText(candidate.discountPercent || '0')) found.push(`نسبة خصم «${candidate.productName}» لازم تكون من صفر لـ 100.`)
    return found
  }

  const addEntryLine = useCallback((candidate: EntryState): boolean => {
    const found = entryProblems(candidate)
    if (found.length > 0) { setProblems(found); return false }
    if (!candidate.productId) return false
    const unit = candidate.units.find((item) => item.unitDefinitionId === candidate.unitDefinitionId)
    setLines((current) => [...current, {
      key: nextKey(),
      catalogProductId: candidate.productId!,
      productName: candidate.productName,
      unitDefinitionId: candidate.unitDefinitionId,
      unitName: unit?.unitNameAr ?? 'وحدة',
      isExpiryTracked: candidate.isExpiryTracked,
      quantityText: candidate.quantityText.trim(),
      bonusQuantityText: candidate.bonusQuantityText.trim(),
      expiryDate: candidate.expiryDate,
      batchReference: candidate.batchReference.trim(),
      publicPrice: candidate.publicPrice.trim(),
      discountPercent: candidate.discountPercent.trim() || '0',
    }])
    setEntry(emptyEntry)
    setProblems([])
    focusProductSearch()
    return true
  }, [focusProductSearch])

  // Hidden scanner capture: scanning anywhere on the purchase screen adds the
  // item with this supplier's last public price/discount. No combobox click.
  const handleScan = useCallback(async (barcode: string): Promise<void> => {
    if (postedReadOnly) return
    const currentSupplierId = supplierIdRef.current
    if (!currentSupplierId) {
      pendingScansRef.current.push(barcode)
      setProblems([`اختار المورد الأول — الباركود ${barcode} محفوظ وهيتضاف للفاتورة أول ما تختار المورد.`])
      window.setTimeout(() => supplierSearchRef.current?.querySelector<HTMLButtonElement>('button[role="combobox"]')?.focus(), 60)
      return
    }
    if (entryRef.current.productId) {
      // An unfinished entry (usually waiting for expiry) keeps priority.
      pendingScansRef.current.push(barcode)
      setNotice(`الباركود ${barcode} محفوظ — كمّل الصنف اللي قدامك وهيتضاف بعده على طول.`)
      return
    }
    setLastProductSearch(barcode)
    try {
      const result = await purchasesApi.supplierProductLookup(currentSupplierId, barcode)
      if (result.supplierBalance != null) setLookupBalance(result.supplierBalance)
      if (result.maxPayableLimit !== undefined) setLookupLimit(result.maxPayableLimit)
      for (const item of result.items) lookupCache.current.set(item.catalogProductId, item)
      const exact = result.items.filter(
        (item) => item.barcode?.trim().toLowerCase() === barcode.trim().toLowerCase(),
      )
      if (exact.length === 0) {
        setProblems([`مش لاقي صنف بالباركود ده: ${barcode} — ابحث بالاسم أو ضيفه صنف جديد من هنا.`])
        return
      }
      if (exact.length > 1) {
        setProblems(['الباركود ده مرتبط بأكتر من صنف — اختار الصنف الصح من بحث الأصناف.'])
        focusProductSearch()
        return
      }
      const candidate = entryFromLookupItem(exact[0])
      if (candidate.isExpiryTracked) {
        setEntry(candidate)
        setProblems([`اكتب تاريخ صلاحية «${candidate.productName}» وبعدين ضيفه للفاتورة.`])
        window.setTimeout(() => document.getElementById('entry-expiry')?.focus(), 60)
        return
      }
      const existingLine = linesRef.current.find((line) =>
        line.catalogProductId === candidate.productId
        && line.unitDefinitionId === candidate.unitDefinitionId
        && !line.expiryDate && !line.batchReference && !line.bonusQuantityText
        && line.publicPrice === candidate.publicPrice
        && line.discountPercent === (candidate.discountPercent || '0'))
      if (existingLine) {
        setLines((current) => current.map((line) => line.key === existingLine.key
          ? { ...line, quantityText: addExact(line.quantityText || '0', '1') }
          : line))
        setProblems([])
        setNotice(`اتزودت كمية «${candidate.productName}» علبة.`)
        return
      }
      addEntryLine(candidate)
    } catch {
      setProblems(['حصلت مشكلة واحنا بندور على الصنف بالباركود، جرّب تمسح تاني.'])
    }
  }, [addEntryLine, entryFromLookupItem, focusProductSearch, postedReadOnly])

  // Apply scans that were waiting for a supplier or a finished entry, in order.
  useEffect(() => {
    if (!supplierId || entry.productId || processingPendingScanRef.current || pendingScansRef.current.length === 0) return
    const next = pendingScansRef.current.shift()
    if (!next) return
    processingPendingScanRef.current = true
    void handleScan(next).finally(() => {
      processingPendingScanRef.current = false
      setPendingScanTick((tick) => tick + 1)
    })
  }, [supplierId, entry.productId, handleScan, pendingScanTick])

  const onQuickCreated = (created: QuickProductCreated) => {
    const units: SupplierProductLookupUnit[] = created.units.map((unit) => ({ unitDefinitionId: unit.unitDefinitionId, unitNameAr: unit.unitNameAr, unitsPerReferenceUnit: unit.unitsPerReferenceUnit, publicPrice: unit.priceText, priceKind: unit.priceKind, baseUnitDefinitionId: unit.baseUnitDefinitionId }))
    const candidate: EntryState = {
      productId: created.product.id,
      productName: created.product.nameAr,
      isExpiryTracked: created.isExpiryTracked,
      units,
      unitDefinitionId: units[0]?.unitDefinitionId ?? '',
      quantityText: entry.quantityText || '1',
      bonusQuantityText: entry.bonusQuantityText,
      expiryDate: entry.expiryDate,
      batchReference: entry.batchReference,
      publicPrice: created.publicPrice,
      discountPercent: '0',
    }
    setNotice(`اتضاف صنف «${created.product.nameAr}» ورجع لنفس الفاتورة.`)
    if (candidate.isExpiryTracked && !candidate.expiryDate) {
      setEntry(candidate)
      setProblems([`اكتب تاريخ صلاحية «${candidate.productName}» وبعدين ضيفه للفاتورة.`])
      window.setTimeout(() => document.getElementById('entry-expiry')?.focus(), 60)
      return
    }
    addEntryLine(candidate)
  }

  const updateLine = (key: string, patch: Partial<EditableLine>) => setLines((current) => current.map((line) => (line.key === key ? { ...line, ...patch } : line)))

  const collectLines = (): { collected: EditableLine[]; found: string[] } => {
    if (!entry.productId) return { collected: lines, found: [] }
    const found = entryProblems(entry)
    if (found.length > 0) return { collected: lines, found }
    const unit = entry.units.find((item) => item.unitDefinitionId === entry.unitDefinitionId)
    return {
      collected: [...lines, { key: nextKey(), catalogProductId: entry.productId, productName: entry.productName, unitDefinitionId: entry.unitDefinitionId, unitName: unit?.unitNameAr ?? 'وحدة', isExpiryTracked: entry.isExpiryTracked, quantityText: entry.quantityText.trim(), bonusQuantityText: entry.bonusQuantityText.trim(), expiryDate: entry.expiryDate, batchReference: entry.batchReference.trim(), publicPrice: entry.publicPrice.trim(), discountPercent: entry.discountPercent.trim() || '0' }],
      found: [],
    }
  }

  const validateInvoice = (collected: EditableLine[], forHold: boolean): string[] => {
    const found: string[] = []
    if (!supplierId) found.push('اختار المورد الأول — الفاتورة بتبدأ بالمورد.')
    if (!storeLocationId) found.push('مفيش مخزن استلام مختار.')
    if (!invoiceDate && !pharmacyTime.data?.businessDate) found.push('تاريخ الفاتورة لسه بيتحمّل من الخادم — استنى لحظة أو اكتبه بنفسك.')
    if (forHold) return found
    if (collected.length === 0) found.push('ضيف صنف واحد على الأقل للفاتورة.')
    collected.forEach((line, index) => {
      if (!isValidPositiveQuantity(line.quantityText)) found.push(`سطر ${index + 1} «${line.productName}»: الكمية مش صحيحة.`)
      if (line.bonusQuantityText.trim() && !isValidNonNegativeQuantity(line.bonusQuantityText)) found.push(`سطر ${index + 1} «${line.productName}»: كمية البونص مش صحيحة.`)
      if (line.isExpiryTracked && !line.expiryDate) found.push(`سطر ${index + 1} «${line.productName}»: ناقص تاريخ الصلاحية.`)
      if (!isValidMoneyText(line.publicPrice)) found.push(`سطر ${index + 1} «${line.productName}»: اكتب سعر الجمهور.`)
      if (!isValidDiscountPercentText(line.discountPercent || '0')) found.push(`سطر ${index + 1} «${line.productName}»: نسبة الخصم لازم تكون من صفر لـ 100.`)
    })
    if (paymentMode === 'Partial' && !isValidMoneyText(paidAmount, { allowZero: true })) found.push('اكتب المبلغ المدفوع كاش دلوقتي.')
    if (overLimit) found.push(`الفاتورة هتخلي مديونية المورد ${balanceAfter} ج.م، وده فوق الحد الأقصى ${maxPayableLimit} ج.م. علّق الفاتورة وارفع الحد من شاشة المورد، أو قلّل الفاتورة.`)
    return found
  }

  const buildRequest = (collected: EditableLine[]): SavePurchaseRequest => {
    const collectedTotals = purchaseTotalsText(collected)
    return {
      id: mode === 'held' ? id : undefined,
      supplierId: supplierId!,
      storeLocationId,
      supplierInvoiceNumber: supplierInvoiceNumber.trim() || null,
      invoiceDate: invoiceDate || pharmacyTime.data?.businessDate || '',
      paymentMode,
      paidAmount: paymentMode === 'Cash' ? collectedTotals.payableTotal : paymentMode === 'Partial' ? paidAmount.trim() || '0' : '0',
      idempotencyKey: sessionKey,
      notes: notes.trim() || null,
      concurrencyToken: existing?.concurrencyToken,
      lines: collected.map((line): SavePurchaseLineRequest => ({
        id: line.id ?? null,
        catalogProductId: line.catalogProductId,
        unitDefinitionId: line.unitDefinitionId,
        quantityText: line.quantityText.trim(),
        bonusQuantityText: line.bonusQuantityText.trim() || null,
        expiryDate: line.expiryDate || null,
        batchReference: line.batchReference.trim() || null,
        publicPrice: line.publicPrice.trim(),
        discountPercent: line.discountPercent.trim() || '0',
      })),
    }
  }

  const submit = async (action: 'save' | 'hold') => {
    setNotice('')
    const { collected, found: entryFound } = collectLines()
    const found = [...entryFound, ...validateInvoice(collected, action === 'hold')]
    setProblems(found)
    if (found.length > 0) {
      if (!supplierId) supplierSearchRef.current?.querySelector<HTMLButtonElement>('button[role="combobox"]')?.focus()
      return
    }
    try {
      if (mode === 'legacy' && existing) {
        await legacyUpdateMutation.mutateAsync({
          id: existing.id,
          data: {
            supplierId: supplierId!, storeLocationId, invoiceNumber: supplierInvoiceNumber.trim() || existing.invoiceNumber, invoiceDate,
            discountTotal: existing.discountTotal, chargesTotal: existing.chargesTotal, idempotencyKey: sessionKey, notes: notes.trim() || null,
            concurrencyToken: existing.concurrencyToken,
            lines: collected.map((line) => ({ catalogProductId: line.catalogProductId, unitDefinitionId: line.unitDefinitionId, quantityText: line.quantityText, bonusQuantityText: line.bonusQuantityText || null, unitCost: netUnitPriceText(line.publicPrice, line.discountPercent || '0') ?? '0', expiryDate: line.expiryDate || null, batchReference: line.batchReference || null })),
          },
        })
        navigate(`/purchases/${existing.id}`)
        return
      }
      const request = buildRequest(collected)
      if (action === 'hold') {
        await holdMutation.mutateAsync(request)
        navigate('/purchases?view=held')
      } else if (mode === 'posted' && id) {
        const saved = await updatePostedMutation.mutateAsync({ id, data: request })
        navigate(`/purchases/${(saved as { id: string }).id}`)
      } else {
        const saved = await saveMutation.mutateAsync(request)
        navigate(`/purchases/${(saved as { id: string }).id}`)
      }
    } catch (error) {
      setProblems([error instanceof ApiError && error.status === 403 ? 'لا تملك صلاحية حفظ فاتورة الشراء دي.' : error instanceof ApiError && error.status === 409 ? 'الفاتورة اتعدلت من مستخدم آخر أو في تعارض؛ أعد تحميل الصفحة وراجعها.' : 'تعذر تنفيذ العملية. الفاتورة زي ما هي قدامك، راجع البيانات وحاول تاني.'])
    }
  }

  if (id && isLoadingExisting) return <div className="p-8 text-center text-sm text-muted-foreground">جاري تحميل الفاتورة...</div>

  const entryNet = netUnitPriceText(entry.publicPrice, entry.discountPercent || '0')
  const entryTotal = payableLineTotalText(entry.quantityText, entry.publicPrice, entry.discountPercent || '0')

  return (
    <div className="mx-auto max-w-6xl space-y-4" dir="rtl">
      <GlobalBarcodeScannerCapture onScan={handleScan} enabled={!postedReadOnly && !isPending} />
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border pb-4">
        <div className="flex items-center gap-3">
          <Link to="/purchases"><Button variant="outline" size="sm" className="size-8 p-0" title="رجوع لفواتير الشراء"><ArrowRight className="size-4" /></Button></Link>
          <div>
            <h1 className="text-xl font-black text-foreground">{mode === 'held' ? 'فاتورة شراء معلقة' : mode === 'posted' ? 'تعديل فاتورة شراء محفوظة' : mode === 'legacy' ? 'تعديل فاتورة (مسار إداري قديم)' : 'فاتورة شراء جديدة'}</h1>
            <p className="mt-0.5 text-xs text-muted-foreground">اختار المورد، ضيف الأصناف بالبحث أو الباركود، وبعدين حفظ أو تعليق — مفيش خطوات تانية.</p>
          </div>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {heldCount > 0 && mode === 'new' && <Link to="/purchases?view=held"><Button type="button" variant="outline" className="gap-1.5 font-bold"><PauseCircle className="size-4" />الفواتير المعلقة ({heldCount})</Button></Link>}
          {mode === 'held' && id && <Button type="button" variant="outline" className="gap-1.5 font-bold text-rose-700 hover:bg-rose-50" disabled={deleteHeldMutation.isPending} onClick={() => { if (window.confirm('تحذف الفاتورة المعلقة دي نهائيًا؟')) void deleteHeldMutation.mutateAsync(id).then(() => navigate('/purchases?view=held')) }}><Trash2 className="size-4" />حذف المعلقة</Button>}
          {mode !== 'legacy' && mode !== 'posted' && <Button type="button" variant="outline" className="gap-1.5 font-bold" disabled={isPending} onClick={() => void submit('hold')}><PauseCircle className="size-4" />تعليق الفاتورة</Button>}
          <Button type="button" className="gap-1.5 px-5 font-bold" disabled={isPending || postedReadOnly} onClick={() => void submit('save')}><Save className="size-4" />{isPending ? 'جاري الحفظ...' : mode === 'legacy' ? 'حفظ التعديل الإداري' : 'حفظ'}</Button>
        </div>
      </div>

      {mode === 'legacy' && <div className="rounded-xl border border-amber-300 bg-amber-50 p-3 text-xs leading-6 text-amber-950">دي فاتورة من المسار القديم (مسودة/اعتماد/استلام). تعديلها هنا إداري، والمسار الطبيعي للفواتير الجديدة هو حفظ أو تعليق بس.</div>}
      {postedReadOnly && <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 p-3 text-sm font-semibold text-rose-900">الفاتورة دي محفوظة ومرحّلة، وتعديلها محتاج صلاحية تعديل فواتير الشراء. تقدر تراجعها هنا، لكن الحفظ مقفول لحسابك.</div>}
      {notice && <div role="status" className="rounded-xl border border-emerald-200 bg-emerald-50 p-3 text-sm font-semibold text-emerald-800">{notice}</div>}
      {problems.length > 0 && (
        <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 p-3.5 text-sm text-rose-800">
          <p className="flex items-center gap-1.5 font-bold"><AlertCircle className="size-4" />ناقص تكمل الآتي قبل الحفظ:</p>
          <ul className="mt-1 list-disc space-y-0.5 ps-5">{problems.map((problem) => <li key={problem}>{problem}</li>)}</ul>
        </div>
      )}

      {/* Supplier first */}
      <section className="rounded-xl border border-border bg-white p-4 shadow-xs dark:bg-card">
        <div className="grid gap-3 md:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)_auto] md:items-end">
          <div ref={supplierSearchRef}>
            <FormField label="المورد / شركة التوزيع" required>
              <Combobox
                options={supplierId ? [{ value: supplierId, label: supplierLabel || supplierDetail?.nameAr || 'المورد المختار' }] : []}
                value={supplierId}
                onChange={(value) => { setSupplierId(value); setLookupBalance(null); setLookupLimit(null); setEntry(emptyEntry); if (value) focusProductSearch() }}
                asyncSearch={searchSuppliers}
                placeholder="ابحث واختار المورد الأول..."
                searchPlaceholder="اكتب أول حروف اسم المورد..."
                emptyMessage="مفيش مورد بالاسم ده"
              />
            </FormField>
          </div>
          <FormField label="رقم فاتورة المورد (لو موجود)">
            <Input value={supplierInvoiceNumber} onChange={(event) => setSupplierInvoiceNumber(event.target.value)} dir="ltr" placeholder="رقم الفاتورة الورقية" />
          </FormField>
          <details className="text-xs text-muted-foreground">
            <summary className="cursor-pointer font-semibold">المخزن والتاريخ والملاحظات</summary>
            <div className="mt-2 grid gap-2">
              <FormField label="مخزن الاستلام"><Combobox options={(storesData?.items ?? []).map((store) => ({ value: store.id, label: store.nameAr, description: store.code }))} value={storeLocationId || null} onChange={(value) => setStoreLocationId(value ?? '')} placeholder="اختار المخزن" /></FormField>
              <FormField label="تاريخ الفاتورة"><Input type="date" value={invoiceDate} onChange={(event) => setInvoiceDate(event.target.value)} /></FormField>
              <FormField label="ملاحظات"><Input value={notes} onChange={(event) => setNotes(event.target.value)} placeholder="ملاحظة اختيارية" /></FormField>
            </div>
          </details>
        </div>
        {supplierId && (
          <div className="mt-3 flex flex-wrap items-center gap-x-5 gap-y-1.5 rounded-lg bg-emerald-50/70 px-3 py-2 text-sm dark:bg-muted/40">
            <span>علينا للمورد قبل الفاتورة: {balanceBefore !== null ? <MoneyDisplay value={balanceBefore} /> : <strong>غير معروف لسه</strong>}</span>
            <span>بعد الفاتورة دي: {balanceAfter !== null ? <MoneyDisplay value={balanceAfter} /> : <strong>—</strong>}</span>
            {maxPayableLimit && <span className={overLimit ? 'font-bold text-rose-700' : 'text-muted-foreground'}>الحد الأقصى للمديونية: <MoneyDisplay value={maxPayableLimit} /></span>}
            {overLimit && <span className="flex items-center gap-1 font-bold text-rose-700"><AlertTriangle className="size-4" />الفاتورة هتعدي حد المديونية — الحفظ هيقف، وتقدر تعلّقها وترفع الحد من شاشة المورد.</span>}
          </div>
        )}
      </section>

      {/* Fast line entry */}
      <section className="space-y-3 rounded-xl border border-emerald-200/60 bg-emerald-50/50 p-4 dark:border-border dark:bg-card">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-sm font-extrabold text-foreground">ضيف صنف — ابحث بالاسم أو امسح الباركود</h2>
          <Button type="button" variant="outline" size="sm" className="gap-1.5 font-bold" disabled={!supplierId} onClick={() => setQuickAddOpen(true)}><Plus className="size-4" />صنف جديد مش موجود؟ ضيفه من هنا</Button>
        </div>
        {!supplierId && <p className="text-xs font-semibold text-amber-800">اختار المورد الأول عشان أسعار الجمهور وآخر خصم لكل صنف ييجوا جاهزين.</p>}
        <div className="grid items-end gap-2 md:grid-cols-[minmax(200px,2fr)_minmax(110px,0.9fr)_repeat(3,minmax(80px,0.7fr))]">
          <div ref={productSearchRef}>
            <FormField label="الصنف" required>
              <Combobox
                options={entry.productId ? [{ value: entry.productId, label: entry.productName }] : []}
                value={entry.productId}
                onChange={selectProduct}
                asyncSearch={searchProducts}
                disabled={!supplierId}
                placeholder="اكتب حرفين من الاسم أو امسح الباركود..."
                searchPlaceholder="اسم الصنف أو الباركود"
                emptyMessage="مفيش صنف مطابق — ضيفه من زرار «صنف جديد»"
                debounceMs={200}
              />
            </FormField>
          </div>
          <FormField label="الوحدة">
            <Combobox options={entry.units.map((unit) => ({ value: unit.unitDefinitionId, label: unit.unitNameAr }))} value={entry.unitDefinitionId || null} onChange={changeEntryUnit} disabled={!entry.productId || entry.units.length === 0} placeholder="الوحدة" clearable={false} searchable={entry.units.length > 4} />
          </FormField>
          <FormField label="الكمية" required><Input inputMode="decimal" dir="ltr" value={entry.quantityText} disabled={!entry.productId} onChange={(event) => setEntry({ ...entry, quantityText: event.target.value })} /></FormField>
          <FormField label="بونص"><Input inputMode="decimal" dir="ltr" value={entry.bonusQuantityText} disabled={!entry.productId} onChange={(event) => setEntry({ ...entry, bonusQuantityText: event.target.value })} placeholder="0" /></FormField>
          <FormField label={entry.isExpiryTracked ? 'تاريخ الصلاحية *' : 'تاريخ الصلاحية'}>
            <Input id="entry-expiry" type="date" value={entry.expiryDate} disabled={!entry.productId} error={entry.isExpiryTracked && !entry.expiryDate} className={entry.isExpiryTracked && !entry.expiryDate ? 'border-rose-400 bg-rose-50' : undefined} onChange={(event) => setEntry({ ...entry, expiryDate: event.target.value })} />
          </FormField>
        </div>
        {entry.productId && entry.isExpiryTracked && !entry.expiryDate && <p className="flex items-center gap-1.5 text-xs font-bold text-rose-700"><CalendarClock className="size-4" />الصنف ده بيتلاحق بالصلاحية — اكتب تاريخ الصلاحية اللي على العلبة (يوم/شهر/سنة) عشان الفاتورة تتحفظ.</p>}
        <div className="grid items-end gap-2 md:grid-cols-[repeat(4,minmax(100px,1fr))_auto]">
          <FormField label="سعر الجمهور (ج.م)" required><Input inputMode="decimal" dir="ltr" value={entry.publicPrice} disabled={!entry.productId} onChange={(event) => setEntry({ ...entry, publicPrice: event.target.value })} placeholder="0.00" /></FormField>
          <FormField label="خصم المورد %"><Input inputMode="decimal" dir="ltr" value={entry.discountPercent} disabled={!entry.productId} onChange={(event) => setEntry({ ...entry, discountPercent: event.target.value })} placeholder="آخر خصم بييجي جاهز" /></FormField>
          <FormField label="سعر الشراء الصافي"><div className="flex h-10 items-center rounded-lg border border-input bg-white px-3 dark:bg-card">{entryNet !== null ? <MoneyDisplay value={entryNet} /> : <span className="text-xs text-muted-foreground">بيتحسب لوحده</span>}</div></FormField>
          <FormField label="إجمالي السطر"><div className="flex h-10 items-center rounded-lg border border-input bg-white px-3 font-bold dark:bg-card">{entryTotal !== null ? <MoneyDisplay value={entryTotal} /> : <span className="text-xs text-muted-foreground">—</span>}</div></FormField>
          <Button type="button" className="h-10 gap-1 font-bold" disabled={!entry.productId} onClick={() => addEntryLine(entry)}><Plus className="size-4" />ضيف للفاتورة</Button>
        </div>
        <details className="text-xs text-muted-foreground">
          <summary className="cursor-pointer font-semibold">رقم التشغيلة (اختياري)</summary>
          <div className="mt-2 max-w-xs"><Input value={entry.batchReference} disabled={!entry.productId} onChange={(event) => setEntry({ ...entry, batchReference: event.target.value })} dir="ltr" placeholder="لو مكتوب على العلبة" /></div>
        </details>
      </section>

      {/* Lines, inline editable */}
      <section className="overflow-hidden rounded-xl border border-border bg-white shadow-xs dark:bg-card">
        <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border bg-muted/30 p-3">
          <span className="text-xs font-bold text-foreground">أصناف الفاتورة ({lines.length}) — عدّل أي رقم في مكانه</span>
          <span className="text-xs text-muted-foreground">البونص بيدخل المخزن ومش بيتحسب في المطلوب للمورد</span>
        </div>
        <div className="min-h-[260px] max-h-[58vh] overflow-auto">
          <table className="w-full text-start text-xs">
            <thead className="sticky top-0 z-10 border-b border-border bg-muted/95 font-bold text-muted-foreground backdrop-blur-xs shadow-[0_1px_0_0_var(--border)]">
              <tr>
                <th className="p-2 text-center">#</th><th className="p-2 text-start">الصنف</th><th className="p-2 text-center">الوحدة</th>
                <th className="p-2 text-center">الكمية</th><th className="p-2 text-center">بونص</th><th className="p-2 text-center">الصلاحية</th>
                <th className="p-2 text-center">سعر الجمهور</th><th className="p-2 text-center">خصم %</th><th className="p-2 text-center">الصافي</th>
                <th className="p-2 text-center">الإجمالي</th><th className="p-2 text-center">حذف</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {lines.length === 0 ? (
                <tr><td colSpan={11} className="p-6 text-center text-muted-foreground">لسه مفيش أصناف. اختار المورد وبعدين ضيف أول صنف من فوق.</td></tr>
              ) : lines.map((line, index) => {
                const net = netUnitPriceText(line.publicPrice, line.discountPercent || '0')
                const total = payableLineTotalText(line.quantityText, line.publicPrice, line.discountPercent || '0')
                const missingExpiry = line.isExpiryTracked && !line.expiryDate
                return (
                  <tr key={line.key} className={missingExpiry ? 'bg-rose-50/70' : undefined}>
                    <td className="p-2 text-center font-bold text-muted-foreground">{index + 1}</td>
                    <td className="min-w-36 p-2 font-bold text-foreground">{line.productName}{line.isExpiryTracked && <span className="ms-1.5 rounded-full border border-sky-200 bg-sky-50 px-1.5 py-0.5 text-[10px] font-bold text-sky-800">صلاحية</span>}</td>
                    <td className="p-2 text-center">{line.unitName}</td>
                    <td className="p-1.5"><Input aria-label={`كمية ${line.productName}`} inputMode="decimal" dir="ltr" className="h-8 min-w-16 text-center font-bold" value={line.quantityText} onChange={(event) => updateLine(line.key, { quantityText: event.target.value })} /></td>
                    <td className="p-1.5"><Input aria-label={`بونص ${line.productName}`} inputMode="decimal" dir="ltr" className="h-8 min-w-16 text-center" value={line.bonusQuantityText} placeholder="0" onChange={(event) => updateLine(line.key, { bonusQuantityText: event.target.value })} /></td>
                    <td className="p-1.5"><Input aria-label={`صلاحية ${line.productName}`} type="date" className={`h-8 min-w-36 ${missingExpiry ? 'border-rose-400 bg-white' : ''}`} error={missingExpiry} value={line.expiryDate} onChange={(event) => updateLine(line.key, { expiryDate: event.target.value })} />{missingExpiry && <span className="mt-0.5 block text-[10px] font-bold text-rose-700">ناقص تاريخ الصلاحية</span>}</td>
                    <td className="p-1.5"><Input aria-label={`سعر جمهور ${line.productName}`} inputMode="decimal" dir="ltr" className="h-8 min-w-20 text-center" value={line.publicPrice} onChange={(event) => updateLine(line.key, { publicPrice: event.target.value })} /></td>
                    <td className="p-1.5"><Input aria-label={`خصم ${line.productName}`} inputMode="decimal" dir="ltr" className="h-8 min-w-16 text-center" value={line.discountPercent} onChange={(event) => updateLine(line.key, { discountPercent: event.target.value })} /></td>
                    <td className="p-2 text-center">{net !== null ? <MoneyDisplay value={net} /> : '—'}</td>
                    <td className="p-2 text-center font-bold">{total !== null ? <MoneyDisplay value={total} /> : '—'}</td>
                    <td className="p-2 text-center"><button type="button" aria-label={`حذف ${line.productName}`} className="p-1 text-muted-foreground transition-colors hover:text-destructive" onClick={() => setLines((current) => current.filter((item) => item.key !== line.key))}><Trash2 className="size-4" /></button></td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      </section>

      {/* Totals + payment */}
      <section className="grid gap-4 rounded-xl border border-border bg-white p-4 shadow-xs dark:bg-card md:grid-cols-2">
        <div className="space-y-1.5 text-sm">
          <div className="flex justify-between"><span className="text-muted-foreground">قيمة الأصناف بسعر الجمهور</span><MoneyDisplay value={totals.publicTotal} /></div>
          <div className="flex justify-between text-emerald-700"><span>الخصم (ربحك لما تبيع بسعر الجمهور)</span><MoneyDisplay value={totals.discountTotal} /></div>
          <div className="flex justify-between border-t border-border pt-1.5 text-base font-black"><span>المطلوب للمورد</span><MoneyDisplay value={totals.payableTotal} /></div>
          {supplierId && balanceBefore !== null && <div className="flex justify-between text-xs text-muted-foreground"><span>مديونية المورد: قبل {balanceBefore} ج.م</span><span>بعد الفاتورة {balanceAfter} ج.م</span></div>}
        </div>
        <div className="grid items-end gap-2 sm:grid-cols-2">
          <FormField label="طريقة الدفع">
            <Combobox options={paymentOptions} value={paymentMode} onChange={(value) => setPaymentMode((value as PurchasePaymentMode) || 'Credit')} clearable={false} searchable={false} />
          </FormField>
          {paymentMode === 'Partial' ? (
            <FormField label="المدفوع كاش دلوقتي (ج.م)" required><Input inputMode="decimal" dir="ltr" value={paidAmount} onChange={(event) => setPaidAmount(event.target.value)} placeholder="مثال: 500" /></FormField>
          ) : (
            <div className="pb-2 text-xs leading-5 text-muted-foreground">{paymentMode === 'Cash' ? 'الفاتورة هتتسجل في حساب المورد مدفوعة بالكامل، والمديونية مش هتزيد.' : 'المبلغ كله هيتسجل آجل على حساب المورد وتسدده بعدين من الحسابات.'}</div>
          )}
          {paymentMode === 'Partial' && isValidMoneyText(paidAmount, { allowZero: true }) && compareExact(paidAmount, totals.payableTotal) < 0 && (
            <div className="text-xs text-muted-foreground sm:col-span-2">الباقي آجل على حساب المورد: <MoneyDisplay value={supplierBalanceAfterText('0', totals.payableTotal, paidAmount)} /></div>
          )}
        </div>
      </section>

      <div className="flex flex-wrap items-center justify-end gap-2 pb-2">
        {mode !== 'legacy' && mode !== 'posted' && <Button type="button" variant="outline" className="gap-1.5 font-bold" disabled={isPending} onClick={() => void submit('hold')}><PauseCircle className="size-4" />تعليق الفاتورة</Button>}
        <Button type="button" className="gap-1.5 px-6 font-bold" disabled={isPending || postedReadOnly} onClick={() => void submit('save')}><Save className="size-4" />{isPending ? 'جاري الحفظ...' : 'حفظ'}</Button>
      </div>

      <QuickProductDialog
        open={quickAddOpen}
        onOpenChange={(open) => { setQuickAddOpen(open); if (!open) focusProductSearch() }}
        initialName={/^\d+$/.test(lastProductSearch) ? '' : lastProductSearch}
        initialBarcode={/^\d+$/.test(lastProductSearch) ? lastProductSearch : ''}
        onCreated={onQuickCreated}
      />
    </div>
  )
}
