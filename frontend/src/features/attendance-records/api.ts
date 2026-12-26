import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiClient, get } from '../../services/apiClient'
import type { AttendanceRecord, AttendanceStats, BatchResult, ImportPreview, PagedResult } from '../../types'

export const useAttendanceRecords = (params: object) => useQuery({
  queryKey: ['attendance-records', 'list', params],
  queryFn: ({ signal }) => get<PagedResult<AttendanceRecord>>('/attendance-records', params, signal),
  placeholderData: keepPreviousData,
})

export const useAttendanceStats = () => useQuery({
  queryKey: ['attendance-records', 'stats'],
  queryFn: ({ signal }) => get<AttendanceStats>('/attendance-records/stats', undefined, signal),
})

export const useAttendanceRecord = (id: string) => useQuery({
  queryKey: ['attendance-records', 'detail', id],
  queryFn: ({ signal }) => get<AttendanceRecord>(`/attendance-records/${encodeURIComponent(id)}`, undefined, signal),
})

export async function previewImport(file: File) {
  const form = new FormData()
  form.append('file', file)
  return (await apiClient.post<ImportPreview>('/attendance-records/import/preview', form)).data
}

export const commitImport = async (previewId: string) =>
  (await apiClient.post<BatchResult>('/attendance-records/import/commit', { previewId })).data
