import { useQuery } from '@tanstack/react-query'
import type { DeviceType, Location, Organization } from '../types'
import { codeLabel } from '../utils/format'
import { get } from './apiClient'

const lookup = <T,>(url: string) => ({
  queryKey: ['lookups', url],
  queryFn: ({ signal }: { signal: AbortSignal }) => get<T[]>(url, undefined, signal),
  staleTime: 5 * 60_000,
})

export function useLookups() {
  const types = useQuery(lookup<DeviceType>('/device-types'))
  const organizations = useQuery(lookup<Organization>('/organizations'))
  const locations = useQuery(lookup<Location>('/locations'))
  return {
    types: types.data?.map((item) => ({ value: item.id, label: item.name })) ?? [],
    organizations: organizations.data?.map((item) => ({ value: item.id, label: codeLabel(item.code, item.name) })) ?? [],
    locations: locations.data?.map((item) => ({ value: item.id, label: codeLabel(item.code, item.name) })) ?? [],
    zkTecoTypeId: types.data?.find((item) => item.code === 'ZKTECO')?.id,
    loading: types.isLoading || organizations.isLoading || locations.isLoading,
    error: types.error ?? organizations.error ?? locations.error,
  }
}

/** Filters live in the URL, so their option values are strings. */
export const asFilterOptions = (options: { value: number; label: string }[]) =>
  options.map(({ value, label }) => ({ value: String(value), label }))
