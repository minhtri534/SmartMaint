import { apiClient } from '@/lib/api-client'
import type { AiActivityFilters, AiActivityPage, AiActivitySummary } from './types'

export const aiActivityApi = {
  /** GET /api/ai-activity — Administrator only */
  list: ({ page, ...filters }: AiActivityFilters) =>
    apiClient
      .get<AiActivityPage>('/ai-activity', { params: { ...filters, page, pageSize: 25 } })
      .then((r) => r.data),
  /** GET /api/ai-activity/summary — the counts for the same filters */
  summary: ({ page: _page, ...filters }: AiActivityFilters) =>
    apiClient
      .get<AiActivitySummary>('/ai-activity/summary', { params: filters })
      .then((r) => r.data),
}

export const aiActivityKeys = {
  all: ['ai-activity'] as const,
  list: (filters: AiActivityFilters) => [...aiActivityKeys.all, 'list', filters] as const,
  summary: (filters: Omit<AiActivityFilters, 'page'>) =>
    [...aiActivityKeys.all, 'summary', filters] as const,
}
