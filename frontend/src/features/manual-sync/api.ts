import { apiClient } from '../../services/apiClient'
import type { BatchResult, ManualConnectRequest, ManualPreview } from '../../types'

export const connectDevice = async (request: ManualConnectRequest) =>
  (await apiClient.post<ManualPreview>('/manual-sync/connect', request)).data

export const executeManualSync = async (previewId: string) =>
  (await apiClient.post<BatchResult>('/manual-sync/execute', { previewId })).data
