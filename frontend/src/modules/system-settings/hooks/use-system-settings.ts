import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { systemSettingsApi } from '../services/system-settings.api'
import type { UpdateBarcodeLabelConfigRequest, UpdatePharmacyProfileRequest, UpdateReceiptPrintConfigRequest } from '../types/system-settings.types'

export const systemSettingsKeys = {
  profile: ['system-settings', 'profile'] as const,
  receipt: ['system-settings', 'receipt'] as const,
  barcode: ['system-settings', 'barcode'] as const,
}

export function usePharmacyProfile() {
  return useQuery({ queryKey: systemSettingsKeys.profile, queryFn: systemSettingsApi.profile, retry: false })
}

export function useUpdatePharmacyProfile() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (request: UpdatePharmacyProfileRequest) => systemSettingsApi.updateProfile(request), onSuccess: (data) => queryClient.setQueryData(systemSettingsKeys.profile, data) })
}

export function useReceiptPrintConfig() {
  return useQuery({ queryKey: systemSettingsKeys.receipt, queryFn: systemSettingsApi.receipt, retry: false })
}

export function useUpdateReceiptPrintConfig() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (request: UpdateReceiptPrintConfigRequest) => systemSettingsApi.updateReceipt(request), onSuccess: (data) => queryClient.setQueryData(systemSettingsKeys.receipt, data) })
}

export function useBarcodeLabelConfig() {
  return useQuery({ queryKey: systemSettingsKeys.barcode, queryFn: systemSettingsApi.barcode, retry: false })
}

export function useUpdateBarcodeLabelConfig() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (request: UpdateBarcodeLabelConfigRequest) => systemSettingsApi.updateBarcode(request), onSuccess: (data) => queryClient.setQueryData(systemSettingsKeys.barcode, data) })
}
