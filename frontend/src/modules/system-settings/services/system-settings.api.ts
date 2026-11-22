import { apiClient } from '@/common/api/api-client'
import type {
  BarcodeLabelConfig,
  PharmacyProfile,
  ReceiptPrintConfig,
  UpdateBarcodeLabelConfigRequest,
  UpdatePharmacyProfileRequest,
  UpdateReceiptPrintConfigRequest,
} from '../types/system-settings.types'

export const systemSettingsApi = {
  profile: () => apiClient.get<PharmacyProfile>('/system-settings/profile', { activity: 'background' }),
  updateProfile: (request: UpdatePharmacyProfileRequest) => apiClient.put<PharmacyProfile>('/system-settings/profile', request, { activity: 'user' }),
  receipt: () => apiClient.get<ReceiptPrintConfig>('/system-settings/receipt-print', { activity: 'background' }),
  updateReceipt: (request: UpdateReceiptPrintConfigRequest) => apiClient.put<ReceiptPrintConfig>('/system-settings/receipt-print', request, { activity: 'user' }),
  barcode: () => apiClient.get<BarcodeLabelConfig>('/system-settings/barcode-label', { activity: 'background' }),
  updateBarcode: (request: UpdateBarcodeLabelConfigRequest) => apiClient.put<BarcodeLabelConfig>('/system-settings/barcode-label', request, { activity: 'user' }),
}
