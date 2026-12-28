import { apiClient } from '../../services/apiClient'
import type { BatchResult, ManualConnectRequest, ManualPreview } from '../../types'

export const connectDevice = async (request: ManualConnectRequest): Promise<ManualPreview> => {
  const { data } = await apiClient.post<ManualPreview>('/manual-sync/connect', request)
  return { ...data, items: data.items.map((item, index) => ({ ...item, rowNumber: index + 1 })) }
}

export const executeManualSync = async (previewId: string) =>
  (await apiClient.post<BatchResult>('/manual-sync/execute', { previewId })).data
