import { lazy, Suspense, type ComponentType } from 'react'

type RoutePageLoader = () => Promise<{ default: ComponentType }>

/** Defer route screens until navigation, while keeping a small accessible loading state in the shared shell. */
export function lazyRoutePage(load: RoutePageLoader) {
  const Page = lazy(load)

  return function LazyRoutePage() {
    return (
      <Suspense fallback={<div className="py-12 text-center text-sm text-muted-foreground" role="status" aria-live="polite">جار تحميل الشاشة…</div>}>
        <Page />
      </Suspense>
    )
  }
}
