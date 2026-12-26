import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiClient, get } from '../../services/apiClient'
import type { AttendanceRecord, Device, DeviceRequest, DeviceStats, PagedResult, SyncHistory } from '../../types'

export const useDevices = (params: object) => useQuery({
  queryKey: ['devices', 'list', params],
  queryFn: ({ signal }) => get<PagedResult<Device>>('/devices', params, signal),
  placeholderData: keepPreviousData,
})

export const useDeviceStats = () => useQuery({
  queryKey: ['devices', 'stats'],
  queryFn: ({ signal }) => get<DeviceStats>('/devices/stats', undefined, signal),
})

export const useDevice = (id: string) => useQuery({
  queryKey: ['devices', 'detail', id],
  queryFn: ({ signal }) => get<Device>(`/devices/${encodeURIComponent(id)}`, undefined, signal),
})

/** Every device, for pickers. Walks the pages because the API caps a page at 100 rows. */
export const useDeviceOptions = (status?: Device['status']) => useQuery({
  queryKey: ['devices', 'options', status],
  queryFn: async ({ signal }) => {
    const devices: Device[] = []
    for (let pageNumber = 1; ; pageNumber++) {
      const page = await get<PagedResult<Device>>('/devices', { status, pageNumber, pageSize: 100 }, signal)
      devices.push(...page.items)
      if (pageNumber >= page.totalPages) return devices
    }
  },
})

/** Counts that decide whether a device may be deleted; the API checks again on delete. */
export const useDeviceUsage = (deviceId: number) => useQuery({
  queryKey: ['devices', 'usage', deviceId],
  queryFn: async ({ signal }) => {
    const params = { deviceId, pageSize: 1 }
    const [records, histories] = await Promise.all([
      get<PagedResult<AttendanceRecord>>('/attendance-records', params, signal),
      get<PagedResult<SyncHistory>>('/sync-histories', params, signal),
    ])
    return { records: records.totalRecords, histories: histories.totalRecords }
  },
})

export const saveDevice = async (id: number | undefined, request: DeviceRequest) =>
  (id ? await apiClient.put<Device>(`/devices/${id}`, request) : await apiClient.post<Device>('/devices', request)).data

export const deleteDevice = (id: number) => apiClient.delete(`/devices/${id}`)
