import { useState, useEffect } from 'react'
import { Outlet } from 'react-router-dom'
import { TopBar } from './TopBar'
import { Sidebar } from './Sidebar'
import { X } from 'lucide-react'

export function AppLayout() {
  const [mobileSidebarOpen, setMobileSidebarOpen] = useState(false)
  const [sidebarCollapsed, setSidebarCollapsed] = useState<boolean>(() => {
    try {
      return localStorage.getItem('pharma_sidebar_collapsed') === 'true'
    } catch {
      return false
    }
  })

  useEffect(() => {
    try {
      localStorage.setItem('pharma_sidebar_collapsed', String(sidebarCollapsed))
    } catch {
      // Storage unavailable or disabled
    }
  }, [sidebarCollapsed])

  return (
    <div className="min-h-screen bg-background text-foreground flex flex-col" dir="rtl">
      {/* Sticky TopBar with Desktop Collapse Toggle & Mobile Trigger */}
      <TopBar
        sidebarCollapsed={sidebarCollapsed}
        onToggleCollapse={() => setSidebarCollapsed(!sidebarCollapsed)}
        onToggleMobileSidebar={() => setMobileSidebarOpen(true)}
      />

      {/* Main Container: Sidebar + Content */}
      <div className="flex flex-1 overflow-hidden">
        {/* Desktop Sidebar (RTL: on the right side) with collapse support */}
        <div className="hidden lg:block shrink-0">
          <Sidebar
            collapsed={sidebarCollapsed}
            onToggleCollapse={() => setSidebarCollapsed(!sidebarCollapsed)}
            className="sticky top-14 h-[calc(100vh-3.5rem)]"
          />
        </div>

        {/* Mobile Sidebar Overlay Drawer */}
        {mobileSidebarOpen && (
          <div className="fixed inset-0 z-50 flex lg:hidden" role="dialog" aria-modal="true">
            {/* Backdrop */}
            <div
              className="fixed inset-0 bg-foreground/60 backdrop-blur-xs transition-opacity animate-in fade-in"
              onClick={() => setMobileSidebarOpen(false)}
            />

            {/* Sidebar drawer content */}
            <div className="relative flex w-72 max-w-[85vw] flex-1 flex-col bg-card shadow-2xl animate-in slide-in-from-right duration-200">
              <div className="flex items-center justify-between border-b border-border px-4 py-3">
                <span className="text-sm font-bold text-foreground">القائمة الرئيسية</span>
                <button
                  type="button"
                  onClick={() => setMobileSidebarOpen(false)}
                  className="rounded-lg p-1 text-muted-foreground hover:bg-muted hover:text-foreground"
                  aria-label="إغلاق القائمة"
                >
                  <X className="size-5" />
                </button>
              </div>
              <div className="flex-1 overflow-y-auto">
                <Sidebar
                  collapsed={false}
                  onItemClick={() => setMobileSidebarOpen(false)}
                  className="w-full border-none shadow-none"
                />
              </div>
            </div>
          </div>
        )}

        {/* Content Area */}
        <main className="flex-1 min-w-0 overflow-y-auto p-4 sm:p-6 lg:p-8 max-w-7xl mx-auto w-full">
          <Outlet />
        </main>
      </div>
    </div>
  )
}
