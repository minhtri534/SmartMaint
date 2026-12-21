import { apiClient } from '@/lib/api-client'
import type { Schedule, SlotExplanation, SlotRequest, SlotSuggestions } from './types'

/** ScheduleController + the AI sentence of AiController. Read only: nothing here changes a case. */
export const scheduleApi = {
  /** GET /api/schedule?from=&to=&technicianId= — local days, both included. */
  week: (from: string, to: string, technicianId?: number) =>
    apiClient
      .get<Schedule>('/schedule', { params: { from, to, technicianId } })
      .then((r) => r.data),
  /** POST /api/schedule/suggestions — staff and managers. */
  suggestions: (body: SlotRequest) =>
    apiClient.post<SlotSuggestions>('/schedule/suggestions', body).then((r) => r.data),
  /** POST /api/ai/slot-explanation — one AI sentence on the first suggestion (may be unavailable). */
  explanation: (body: SlotRequest) =>
    apiClient.post<SlotExplanation>('/ai/slot-explanation', body).then((r) => r.data),
}

export const scheduleKeys = {
  all: ['schedule'] as const,
  week: (from: string, to: string, technicianId?: number) =>
    [...scheduleKeys.all, 'week', from, to, technicianId ?? 0] as const,
  suggestions: (body: SlotRequest) => [...scheduleKeys.all, 'suggestions', body] as const,
  explanation: (body: SlotRequest) => [...scheduleKeys.all, 'explanation', body] as const,
}
