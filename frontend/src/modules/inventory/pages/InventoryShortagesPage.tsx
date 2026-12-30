import { useMemo, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { AlertTriangle, Check, PackagePlus } from 'lucide-react'
import { Badge, Button, Card, Combobox, GlobalBarcodeScannerCapture, Input, PageHeader, Pagination, SearchField } from '@/common/components'
import { productsApi, useProducts } from '@/modules/products-catalog'
import { usePackagingDefinition } from '@/modules/products-catalog/hooks/use-packaging'
import { useCurrentUser } from '@/modules/identity'
import { useInventoryStores } from '../hooks/use-inventory'
import { useCreateInventoryShortage, useInventoryShortages, useResolveInventoryShortage, useSetMinimumStock } from '../hooks/use-inventory'

export function InventoryShortagesPage() {
  const [search, setSearch] = useState('')
  const [storeId, setStoreId] = useState('')
  const [status, setStatus] = useState('')
  const [page, setPage] = useState(1)
  const [productSearch, setProductSearch] = useState('')
  const [productId, setProductId] = useState('')
  const [unitId, setUnitId] = useState('')
  const [minimum, setMinimum] = useState('')
  const [target, setTarget] = useState('')
  const [requested, setRequested] = useState('1')
  const [notes, setNotes] = useState('')
  const [scanError, setScanError] = useState('')
  const navigate = useNavigate()
  const user = useCurrentUser()
  const canManageMinimum = user.data?.permissions.includes('inventory.minimum-stock.manage') ?? false
  const stores = useInventoryStores({ page: 1, pageSize: 100, lifecycle: 'Active' })
  const products = useProducts({ page: 1, pageSize: 20, search: productSearch, lifecycle: 'Active' })
  const packaging = usePackagingDefinition(productId || undefined)
  const result = useInventoryShortages({ page, pageSize: 25, search: search || undefined, storeId: storeId || undefined, status: status || undefined })
  const saveMinimum = useSetMinimumStock()
  const createShortage = useCreateInventoryShortage()
  const resolve = useResolveInventoryShortage()
  const storeOptions = useMemo(() => [{ value: '', label: 'كل المخازن' }, ...(stores.data?.items ?? []).map(x => ({ value: x.id, label: x.nameAr }))], [stores.data])
  const productOptions = useMemo(() => (products.data?.items ?? []).map(x => ({ value: x.id, label: x.nameAr })), [products.data])
  const unitOptions = useMemo(() => (packaging.data?.levels.filter(x => x.sellable).map(x => ({ value: x.unit.id, label: x.unit.nameAr })) ?? []), [packaging.data])
  const handleScan = async (barcode: string) => {
    setScanError('')
    try {
      const resolution = await productsApi.resolve(barcode)
      if (resolution.outcome === 'SINGLE_MATCH') {
        const match = resolution.matches[0]
        setProductSearch(match.nameAr)
        setProductId(match.productId)
        setUnitId('')
      } else {
        setScanError(resolution.outcome === 'AMBIGUOUS_MATCHES'
          ? 'الباركود ده مرتبط بأكتر من صنف — اختار الصنف الصح من البحث بالاسم.'
          : `مش لاقي صنف بالباركود ده: ${barcode}`)
      }
    } catch {
      setScanError('حصلت مشكلة واحنا بندور على الصنف، جرّب تمسح تاني.')
    }
  }
  const submit = async () => {
    if (!productId || !unitId || !storeId) return
    if (minimum && canManageMinimum) await saveMinimum.mutateAsync({ productId, unitDefinitionId: unitId, storeId, minimumQuantityText: minimum, targetQuantityText: target || null })
    if (requested) await createShortage.mutateAsync({ productId, unitDefinitionId: unitId, storeId, requestedQuantityText: requested, notes: notes || undefined, idempotencyKey: crypto.randomUUID() })
    setMinimum(''); setTarget(''); setRequested(''); setNotes('')
  }
  return <div className="space-y-5">
    <GlobalBarcodeScannerCapture onScan={handleScan} />
    {scanError && <p role="alert" className="rounded-md border border-rose-200 bg-rose-50 p-2.5 text-xs font-medium text-rose-800">{scanError}</p>}
    <div className="flex flex-wrap items-start justify-between gap-3"><PageHeader title="النواقص" subtitle="الأصناف الأقل من حدها المحدد والطلبات اليدوية، حسب الرصيد القابل للبيع فقط." /><span className="flex flex-wrap gap-2"><Button asChild><Link to={`/purchase-orders/new${storeId?`?storeId=${storeId}`:''}`}>اعمل طلبية مجمعة</Link></Button><Button asChild variant="outline"><Link to="/purchase-orders">الطلبيات</Link></Button><Button asChild variant="outline"><Link to="/inventory/expiry">مراجعة الصلاحية</Link></Button></span></div>
    <Card className="space-y-3 p-4"><h2 className="font-bold">تحديد حد أو تسجيل صنف ناقص</h2><p className="text-sm text-muted-foreground">اختار صنف بوحدة معتمدة ومخزن. اكتب الحد الأدنى لتفعيل التنبيه؛ المنتجات من غير حد مش هتظهر تلقائيًا.</p>
      <div className="grid gap-3 md:grid-cols-3"><Input aria-label="بحث الصنف" placeholder="ابحث عن صنف" value={productSearch} onChange={e => setProductSearch(e.target.value)} /><Combobox options={productOptions} value={productId} onChange={value => { setProductId(value); setUnitId('') }} placeholder="اختار الصنف" /><Combobox options={unitOptions} value={unitId} onChange={setUnitId} placeholder="وحدة البيع المعتمدة" />
        <Combobox options={storeOptions} value={storeId} onChange={setStoreId} placeholder="اختار المخزن" />{canManageMinimum && <><Input aria-label="الحد الأدنى" inputMode="decimal" placeholder="الحد الأدنى — اختياري" value={minimum} onChange={e => setMinimum(e.target.value)} /><Input aria-label="كمية الوصول" inputMode="decimal" placeholder="كمية الوصول — اختياري" value={target} onChange={e => setTarget(e.target.value)} /></>}<Input aria-label="الكمية المطلوبة" inputMode="decimal" placeholder="الكمية المطلوبة يدويًا" value={requested} onChange={e => setRequested(e.target.value)} /><Input aria-label="ملاحظات" placeholder="ملاحظات" value={notes} onChange={e => setNotes(e.target.value)} /><Button onClick={() => void submit()} disabled={!productId || !unitId || !storeId || saveMinimum.isPending || createShortage.isPending}><PackagePlus className="me-2 size-4" />حفظ النقص والحد</Button>
      </div>
    </Card>
    <Card className="space-y-3 p-4"><div className="flex flex-wrap gap-2"><div className="min-w-52 flex-1"><SearchField value={search} onChange={value => { setSearch(value); setPage(1) }} placeholder="ابحث في النواقص" /></div><div className="w-56"><Combobox options={storeOptions} value={storeId} onChange={value => { setStoreId(value); setPage(1) }} placeholder="كل المخازن" /></div><div className="w-48"><Combobox options={[{value:'',label:'كل الحالات'},{value:'LowStock',label:'أقل من الحد'},{value:'OutOfStock',label:'نفد'},{value:'Unknown',label:'رصيد غير محسوم'},{value:'Healthy',label:'متوفر'}]} value={status} onChange={value => { setStatus(value); setPage(1) }} placeholder="الحالة" /></div></div>
      <div className="grid gap-3 sm:grid-cols-2"><div className="rounded-lg bg-muted/40 p-3"><b>{result.data?.automaticCount ?? '—'}</b><span className="ms-2 text-sm">تنبيهات تلقائية</span></div><div className="rounded-lg bg-muted/40 p-3"><b>{result.data?.manualCount ?? '—'}</b><span className="ms-2 text-sm">طلبات يدوية</span></div></div>
      {result.isPending ? <p className="py-8 text-center">جاري تحميل النواقص…</p> : result.isError ? <p role="alert" className="py-8 text-center text-destructive">تعذر تحميل النواقص.</p> : !result.data?.items.length ? <p className="py-8 text-center text-muted-foreground">مفيش نواقص مطابقة للفلاتر.</p> : <div className="space-y-2">{result.data.items.map(item => <article key={`${item.kind}-${item.id}`} className="flex flex-wrap items-center justify-between gap-3 rounded-lg border p-3"><div className="min-w-56 flex-1"><div className="flex items-center gap-2 font-bold"><AlertTriangle className="size-4 text-amber-600" />{item.productNameAr}<Badge variant="outline">{item.kind === 'Automatic' ? 'تلقائي' : 'يدوي'}</Badge><Badge variant={item.status === 'Unknown' ? 'warning' : item.status === 'Healthy' || item.status === 'Resolved' ? 'success' : 'secondary'}>{item.status === 'Unknown' ? 'رصيد غير محسوم' : item.status === 'OutOfStock' ? 'نفد' : item.status === 'Healthy' ? 'متوفر' : item.status === 'Resolved' || item.status === 'ResolvedByStock' ? 'تمت التسوية' : 'ناقص'}</Badge></div><p className="mt-1 text-sm text-muted-foreground">{item.storeNameAr} · {item.unitNameAr} · الرصيد القابل للبيع: {item.sellableQuantityText ?? 'غير محسوم'} · الحد: {item.minimumQuantityText ?? '—'} · المقترح: {item.suggestedQuantityText ?? item.remainingQuantityText ?? '—'}</p>{item.notes && <p className="text-sm">{item.notes}</p>}</div><div className="flex gap-2">{item.kind === 'Manual' && item.status !== 'Resolved' && <Button size="sm" variant="outline" disabled={resolve.isPending} onClick={() => { const reason = window.prompt('سبب تسوية النقص؟'); if (reason) void resolve.mutateAsync({ id: item.id, reason }) }}><Check className="me-1 size-4" />تسوية</Button>}{item.kind === 'Manual' && item.status !== 'Resolved' && <Button size="sm" onClick={() => navigate(`/purchase-orders/new?storeId=${item.storeId}`)}>ضيفه لطلبية مجمعة</Button>}{item.kind === 'Automatic' && item.suggestedQuantityText && <Button size="sm" onClick={() => void createShortage.mutateAsync({ productId: item.productId, storeId: item.storeId, unitDefinitionId: item.unitDefinitionId, requestedQuantityText: item.suggestedQuantityText!, idempotencyKey: crypto.randomUUID(), notes: `اعتماد مقترح الحد الأدنى (${item.minimumQuantityText})` }).then(response => navigate(`/purchase-orders/new?storeId=${response.item.storeId}`)).catch(() => window.alert('تعذر اعتماد المقترح. راجع الصلاحيات أو النقص الحالي.'))}>اعتماد المقترح وطلبية مجمعة</Button>}</div></article>)}</div>}
      <Pagination pageIndex={page - 1} pageSize={25} totalCount={result.data?.totalCount ?? 0} onPageChange={index => setPage(index + 1)} />
    </Card>
  </div>
}
