import { describe, it, expect, vi, afterEach } from 'vitest'
import { createRoot } from 'react-dom/client'
import { act } from 'react'
import {
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/common/components/ui/dialog'
import { ConfirmDialog } from './confirm-dialog'
import { DetailDrawer } from '@/common/components/pages/detail-drawer'
import { resetScrollLockForTesting } from '@/common/utils/overlay'

describe('Overlay Components Foundation', () => {
  afterEach(() => {
    resetScrollLockForTesting()
    document.body.innerHTML = ''
  })
  describe('Dialog', () => {
    it('keeps the active input focused when controlled input state rerenders the dialog', async () => {
      const host = document.createElement('div')
      document.body.append(host)
      const root = createRoot(host)
      const renderDialog = (value: string) => (
        <Dialog open onOpenChange={() => {}}>
          <DialogHeader><DialogTitle>إضافة باركود</DialogTitle></DialogHeader>
          <DialogContent><input aria-label="الباركود" autoFocus value={value} readOnly /></DialogContent>
        </Dialog>
      )

      await act(async () => { root.render(renderDialog('')) })
      await act(async () => { await new Promise((resolve) => setTimeout(resolve, 45)) })
      const input = host.querySelector<HTMLInputElement>('input[aria-label="الباركود"]')
      expect(input).toBeTruthy()
      input?.focus()

      await act(async () => { root.render(renderDialog('6')) })
      await act(async () => { await new Promise((resolve) => setTimeout(resolve, 45)) })
      expect(document.activeElement).toBe(input)

      await act(async () => { root.unmount() })
    })

    it('renders with role="dialog", aria-modal="true", and locks scroll', async () => {
      const host = document.createElement('div')
      document.body.append(host)

      await act(async () => {
        createRoot(host).render(
          <Dialog open={true} onOpenChange={() => {}} titleId="dialog-title">
            <DialogHeader>
              <DialogTitle id="dialog-title">نافذة إضافة صنف</DialogTitle>
            </DialogHeader>
            <DialogContent>
              <p>محتوى النافذة التجريبي</p>
            </DialogContent>
          </Dialog>
        )
      })

      const dialogEl = host.querySelector('[role="dialog"]')
      expect(dialogEl).toBeTruthy()
      expect(dialogEl?.getAttribute('aria-modal')).toBe('true')
      expect(dialogEl?.getAttribute('aria-labelledby')).toBe('dialog-title')
      expect(document.body.style.overflow).toBe('hidden')
    })

    it('dismisses on Escape key and restores body scroll', async () => {
      const host = document.createElement('div')
      document.body.append(host)
      const handleOpenChange = vi.fn()

      const root = createRoot(host)
      await act(async () => {
        root.render(
          <Dialog open={true} onOpenChange={handleOpenChange}>
            <DialogContent>
              <button type="button">موافق</button>
            </DialogContent>
          </Dialog>
        )
      })

      await act(async () => {
        window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
      })
      expect(handleOpenChange).toHaveBeenCalledWith(false)

      // Unmount restores scroll
      await act(async () => {
        root.render(<Dialog open={false} onOpenChange={() => {}}><div></div></Dialog>)
      })
      expect(document.body.style.overflow).toBe('')
    })

    it('renders the red close X button and red cancel button in dialog layout', async () => {
      const host = document.createElement('div')
      document.body.append(host)
      const handleClose = vi.fn()

      await act(async () => {
        createRoot(host).render(
          <Dialog open={true} onOpenChange={handleClose}>
            <DialogHeader>
              <DialogTitle>عنوان النافذة</DialogTitle>
            </DialogHeader>
            <DialogContent>
              <p>محتوى</p>
            </DialogContent>
            <DialogFooter>
              <DialogCancelButton>إلغاء</DialogCancelButton>
            </DialogFooter>
          </Dialog>
        )
      })

      const closeBtn = host.querySelector('button[aria-label="إغلاق النافذة"]')
      expect(closeBtn).toBeTruthy()
      expect(closeBtn?.className).toContain('text-rose-500')

      const cancelBtn = Array.from(host.querySelectorAll('button')).find((b) => b.textContent?.includes('إلغاء'))
      expect(cancelBtn).toBeTruthy()
      expect(cancelBtn?.className).toContain('text-rose-600')

      await act(async () => {
        closeBtn?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
      })
      expect(handleClose).toHaveBeenCalledWith(false)
    })
  })

  describe('ConfirmDialog', () => {
    it('renders role="alertdialog" with danger and primary variants', async () => {
      const host = document.createElement('div')
      document.body.append(host)
      const handleConfirm = vi.fn()
      const handleCancel = vi.fn()

      await act(async () => {
        createRoot(host).render(
          <ConfirmDialog
            open={true}
            onOpenChange={handleCancel}
            title="حذف الصنف نهائياً"
            message="هل أنت متأكد من حذف هذا الدواء؟"
            onConfirm={handleConfirm}
            confirmLabel="نعم، احذف"
            cancelLabel="تراجع"
            variant="danger"
          />
        )
      })

      const alertDialog = host.querySelector('[role="alertdialog"]')
      expect(alertDialog).toBeTruthy()
      expect(host.textContent).toContain('حذف الصنف نهائياً')
      expect(host.textContent).toContain('هل أنت متأكد من حذف هذا الدواء؟')

      const buttons = host.querySelectorAll('button')
      const confirmBtn = Array.from(buttons).find((b) => b.textContent?.includes('نعم، احذف'))
      expect(confirmBtn).toBeTruthy()

      await act(async () => {
        confirmBtn?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
      })
      expect(handleConfirm).toHaveBeenCalled()
    })
  })

  describe('Sheet and DetailDrawer', () => {
    it('renders DetailDrawer slide-over with title and action controls', async () => {
      const host = document.createElement('div')
      document.body.append(host)
      const handleOpenChange = vi.fn()

      await act(async () => {
        createRoot(host).render(
          <DetailDrawer
            open={true}
            onOpenChange={handleOpenChange}
            title="تفاصيل الصنف: أوجمنتين"
            subtitle="فحص حركة المبيعات والمخزون"
            actions={<button type="button">طباعة باركود</button>}
          >
            <div>تفاصيل التشغيلات والتواريخ</div>
          </DetailDrawer>
        )
      })

      expect(host.textContent).toContain('تفاصيل الصنف: أوجمنتين')
      expect(host.textContent).toContain('فحص حركة المبيعات والمخزون')
      expect(host.textContent).toContain('طباعة باركود')
      expect(host.textContent).toContain('تفاصيل التشغيلات والتواريخ')

      const closeBtn = host.querySelector('button[aria-label="إغلاق اللوحة الجانبية"]')
      expect(closeBtn).toBeTruthy()

      await act(async () => {
        closeBtn?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
      })
      expect(handleOpenChange).toHaveBeenCalledWith(false)
    })
  })
})
