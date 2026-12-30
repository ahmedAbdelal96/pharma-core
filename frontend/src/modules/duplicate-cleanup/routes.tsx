import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'
const DuplicateCleanupPage=lazyRoutePage(()=>import('./pages/DuplicateCleanupPage').then(m=>({default:m.DuplicateCleanupPage})))
export const duplicateCleanupRoutes=[{path:'/duplicates',element:<RequirePermission permission="duplicates.review"><DuplicateCleanupPage/></RequirePermission>}]
