import { act, renderHook } from '@testing-library/react'
import type { ReactNode } from 'react'
import { MemoryRouter, useLocation } from 'react-router'
import { describe, expect, it } from 'vitest'
import { useListParams } from './useListParams'

const render = (search: string) => renderHook(() => ({ params: useListParams(['q', 'status']), location: useLocation() }), {
  wrapper: ({ children }: { children: ReactNode }) => <MemoryRouter initialEntries={[`/x${search}`]}>{children}</MemoryRouter>,
})

describe('useListParams', () => {
  it('builds the API query from the URL', () => {
    const { result } = render('?q=abc&status=Active&page=3&size=50&sort=port&dir=desc&other=1')
    expect(result.current.params.query).toEqual({ q: 'abc', status: 'Active', pageNumber: 3, pageSize: 50, sortBy: 'port', sortDirection: 'desc' })
  })

  it('falls back to defaults for invalid paging', () => {
    const { result } = render('?page=-2&size=7')
    expect(result.current.params.query).toEqual({ pageNumber: 1, pageSize: 20 })
  })

  it('returns to page 1 when filters or page size change', () => {
    const { result } = render('?page=3&sort=port')
    act(() => result.current.params.applyFilters({ q: '  x ' }))
    expect(result.current.location.search).toBe('?sort=port&q=x')
    act(() => result.current.params.setPage(4))
    act(() => result.current.params.setPage(4, 50))
    expect(result.current.params).toMatchObject({ page: 1, size: 50 })
  })
})
