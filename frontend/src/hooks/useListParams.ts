import { useMemo } from 'react'
import { useSearchParams } from 'react-router'

export const PAGE_SIZES = [10, 20, 50]
const DEFAULT_PAGE_SIZE = 20

export type Filters = Record<string, string>

/** Keeps search, filters, sorting and paging in the query string, so reload, back and shared links work. */
export function useListParams(filterKeys: readonly string[]) {
  const [searchParams, setSearchParams] = useSearchParams()
  const search = searchParams.toString()
  const keys = filterKeys.join(',')

  return useMemo(() => {
    const current = new URLSearchParams(search)
    const filters: Filters = {}
    for (const key of keys.split(',')) {
      const value = current.get(key)
      if (value) filters[key] = value
    }
    const pageValue = Number(current.get('page'))
    const page = Number.isInteger(pageValue) && pageValue > 0 ? pageValue : 1
    const sizeValue = Number(current.get('size'))
    const size = PAGE_SIZES.includes(sizeValue) ? sizeValue : DEFAULT_PAGE_SIZE
    const sort = current.get('sort') ?? undefined
    const direction: 'asc' | 'desc' = current.get('dir') === 'desc' ? 'desc' : 'asc'

    const update = (changes: Record<string, string | number | undefined>, replace = false) => {
      const next = new URLSearchParams(search)
      for (const [key, value] of Object.entries(changes)) {
        if (value === undefined || value === '') next.delete(key)
        else next.set(key, String(value))
      }
      setSearchParams(next, { replace })
    }

    return {
      filters,
      page,
      size,
      sort,
      direction,
      /** Query for the API's list endpoints. */
      query: {
        ...filters,
        pageNumber: page,
        pageSize: size,
        ...(sort && { sortBy: sort, sortDirection: direction }),
      },
      applyFilters: (values: Filters) =>
        update({ ...Object.fromEntries(keys.split(',').map((key) => [key, values[key]?.trim()])), page: undefined }),
      reset: () => setSearchParams({}),
      setPage: (nextPage: number, nextSize = size, replace = false) =>
        update({ page: nextSize === size ? nextPage : 1, size: nextSize }, replace),
      setSort: (key: string | undefined, nextDirection: 'asc' | 'desc') =>
        update({ sort: key, dir: key && nextDirection, page: undefined }),
    }
  }, [search, keys, setSearchParams])
}

export type ListParams = ReturnType<typeof useListParams>
