import type { BarcodeLabelLayout } from '@/common/printing/barcode-label'

export type { BarcodeLabelLayout }

export interface PharmacyProfile {
  id: string
  nameAr: string
  nameEn?: string
  ownerName?: string
  managerName?: string
  phone?: string
  address?: string
  updatedAtUtc: string
  concurrencyToken: number
}

export interface UpdatePharmacyProfileRequest {
  nameAr: string
  nameEn?: string
  ownerName?: string
  managerName?: string
  phone?: string
  address?: string
  concurrencyToken?: number
}

export interface ReceiptPrintConfig {
  id: string
  receiptPharmacyName?: string
  receiptPharmacyPhone?: string
  headerText?: string
  footerText?: string
  copiesPerTransaction: number
  printSalesInvoices?: boolean
  updatedAtUtc: string
  concurrencyToken: number
}

export interface UpdateReceiptPrintConfigRequest {
  receiptPharmacyName?: string
  receiptPharmacyPhone?: string
  headerText?: string
  footerText?: string
  copiesPerTransaction: number
  printSalesInvoices: boolean
  concurrencyToken?: number
}

export interface BarcodeLabelConfig {
  id: string
  labelPharmacyName?: string
  labelPharmacyPhone?: string
  layout?: BarcodeLabelLayout
  updatedAtUtc: string
  concurrencyToken: number
}

export interface UpdateBarcodeLabelConfigRequest {
  labelPharmacyName?: string
  labelPharmacyPhone?: string
  layout?: BarcodeLabelLayout
  concurrencyToken?: number
}
