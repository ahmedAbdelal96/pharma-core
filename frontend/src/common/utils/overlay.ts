import { useEffect, useRef } from 'react'

let scrollLockCount = 0
let originalOverflow = ''

export function acquireScrollLock() {
  if (typeof document === 'undefined') return
  if (scrollLockCount === 0) {
    originalOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
  }
  scrollLockCount++
}

export function releaseScrollLock() {
  if (typeof document === 'undefined') return
  scrollLockCount--
  if (scrollLockCount <= 0) {
    scrollLockCount = 0
    document.body.style.overflow = originalOverflow
  }
}

export function resetScrollLockForTesting() {
  scrollLockCount = 0
  if (typeof document !== 'undefined') {
    document.body.style.overflow = ''
  }
}

const FOCUSABLE_SELECTOR =
  'a[href], button:not([disabled]), textarea:not([disabled]), input:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])'

export interface UseOverlayOptions {
  readonly isOpen: boolean
  readonly onClose: () => void
  readonly closeOnEscape?: boolean
}

export function useOverlayFocusTrap({
  isOpen,
  onClose,
  closeOnEscape = true,
}: UseOverlayOptions) {
  const containerRef = useRef<HTMLDivElement>(null)
  const previousActiveElementRef = useRef<HTMLElement | null>(null)
  const onCloseRef = useRef(onClose)
  onCloseRef.current = onClose

  useEffect(() => {
    if (!isOpen) return

    previousActiveElementRef.current = document.activeElement as HTMLElement | null
    acquireScrollLock()

    // Focus first focusable element or container
    const focusTimer = setTimeout(() => {
      if (!containerRef.current) return
      const focusables = Array.from(
        containerRef.current.querySelectorAll<HTMLElement>(FOCUSABLE_SELECTOR)
      ).filter((el) => el.offsetParent !== null)

      if (focusables.length > 0) {
        const initialFocus = focusables.find((element) => element.hasAttribute('autofocus')) ?? focusables[0]
        initialFocus.focus()
      } else {
        containerRef.current.focus()
      }
    }, 30)

    const handleKeyDown = (e: KeyboardEvent) => {
      if (closeOnEscape && e.key === 'Escape') {
        e.preventDefault()
        e.stopPropagation()
        onCloseRef.current()
        return
      }

      if (e.key === 'Tab' && containerRef.current) {
        const focusables = Array.from(
          containerRef.current.querySelectorAll<HTMLElement>(FOCUSABLE_SELECTOR)
        ).filter((el) => el.offsetParent !== null)

        if (focusables.length === 0) {
          e.preventDefault()
          return
        }

        const firstElement = focusables[0]
        const lastElement = focusables[focusables.length - 1]

        if (e.shiftKey) {
          if (document.activeElement === firstElement || document.activeElement === containerRef.current) {
            e.preventDefault()
            lastElement.focus()
          }
        } else {
          if (document.activeElement === lastElement) {
            e.preventDefault()
            firstElement.focus()
          }
        }
      }
    }

    window.addEventListener('keydown', handleKeyDown)

    return () => {
      clearTimeout(focusTimer)
      window.removeEventListener('keydown', handleKeyDown)
      releaseScrollLock()
      if (previousActiveElementRef.current && typeof previousActiveElementRef.current.focus === 'function') {
        previousActiveElementRef.current.focus()
      }
    }
  }, [isOpen, closeOnEscape])

  return containerRef
}
