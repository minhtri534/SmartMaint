import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { aiActivityApi, aiActivityKeys } from './api'
import type { AiActivityFilters } from './types'

export function useAiActivity(filters: AiActivityFilters) {
  return useQuery({
    queryKey: aiActivityKeys.list(filters),
    queryFn: () => aiActivityApi.list(filters),
    placeholderData: keepPreviousData,
  })
}

export function useAiActivitySummary({ page: _page, ...filters }: AiActivityFilters) {
  return useQuery({
    queryKey: aiActivityKeys.summary(filters),
    queryFn: () => aiActivityApi.summary({ ...filters, page: 1 }),
    placeholderData: keepPreviousData,
  })
}
