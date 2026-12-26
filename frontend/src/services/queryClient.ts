import { QueryClient } from '@tanstack/react-query'
import type { ApiError } from './apiClient'

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 5_000,
      // Client errors will not fix themselves; only retry once when the server is unreachable or failing.
      retry: (count, error) => count < 1 && ((error as ApiError).status === 0 || (error as ApiError).status >= 500),
    },
  },
})

/** Every module reads tables the others write, so any mutation refreshes all business data. Lookups stay cached. */
export const invalidateBusinessData = () =>
  queryClient.invalidateQueries({ predicate: (query) => query.queryKey[0] !== 'lookups' })
