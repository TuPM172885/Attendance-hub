import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiClient, get } from '../../services/apiClient'
import type { PagedResult, SyncConfiguration, SyncConfigurationStats } from '../../types'

export const useSyncConfigurations = (params: object) => useQuery({
  queryKey: ['sync-configurations', 'list', params],
  queryFn: ({ signal }) => get<PagedResult<SyncConfiguration>>('/sync-configurations', params, signal),
  placeholderData: keepPreviousData,
})

export const useSyncConfigurationStats = () => useQuery({
  queryKey: ['sync-configurations', 'stats'],
  queryFn: ({ signal }) => get<SyncConfigurationStats>('/sync-configurations/stats', undefined, signal),
})

export const useSyncConfiguration = (deviceId: string) => useQuery({
  queryKey: ['sync-configurations', 'detail', deviceId],
  queryFn: ({ signal }) => get<SyncConfiguration>(`/sync-configurations/${encodeURIComponent(deviceId)}`, undefined, signal),
})

export const saveSyncConfiguration = async (deviceId: number, request: { schedule: string | null; isEnabled: boolean }) =>
  (await apiClient.put<SyncConfiguration>(`/sync-configurations/${deviceId}`, request)).data

export const setAllSyncStatus = async (isEnabled: boolean) =>
  (await apiClient.patch<{ updated: number; skipped: number }>('/sync-configurations/status', { isEnabled })).data
