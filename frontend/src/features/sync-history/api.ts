import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { get } from '../../services/apiClient'
import type { AttendanceRecord, PagedResult, SyncHistory } from '../../types'

export const useSyncHistories = (params: object) => useQuery({
  queryKey: ['sync-histories', 'list', params],
  queryFn: ({ signal }) => get<PagedResult<SyncHistory>>('/sync-histories', params, signal),
  placeholderData: keepPreviousData,
})

export const useSyncHistory = (id: string) => useQuery({
  queryKey: ['sync-histories', 'detail', id],
  queryFn: ({ signal }) => get<SyncHistory>(`/sync-histories/${encodeURIComponent(id)}`, undefined, signal),
})

export const useSyncHistoryRecords = (id: number, params: object) => useQuery({
  queryKey: ['sync-histories', 'records', id, params],
  queryFn: ({ signal }) => get<PagedResult<AttendanceRecord>>(`/sync-histories/${id}/records`, params, signal),
  placeholderData: keepPreviousData,
})
