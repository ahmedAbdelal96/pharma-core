import { FileScan } from 'lucide-react'

export const LEGACY_IMPORT_NAVIGATION = [
  { id: 'legacy-import', title: 'فحص النسخة القديمة', path: '/legacy-import', icon: FileScan, permission: 'legacy.staging.view' },
] as const
