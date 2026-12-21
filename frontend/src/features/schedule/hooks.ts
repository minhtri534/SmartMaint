import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { scheduleApi, scheduleKeys } from './api'
import type { SlotRequest } from './types'

/** The technicians' days From..To (yyyy-mm-dd). The previous week stays on screen while the next one loads. */
export function useSchedule(from: string, to: string, technicianId?: number, enabled = true) {
  return useQuery({
    queryKey: scheduleKeys.week(from, to, technicianId),
    queryFn: () => scheduleApi.week(from, to, technicianId),
    enabled,
    placeholderData: keepPreviousData,
  })
}

/** Suggested technicians and slots; null = nothing to ask yet. */
export function useSlotSuggestions(body: SlotRequest | null) {
  return useQuery({
    queryKey: scheduleKeys.suggestions(body ?? {}),
    queryFn: () => scheduleApi.suggestions(body!),
    enabled: body !== null,
    staleTime: 30_000,
  })
}

/**
 * The AI's sentence on the first suggestion. Asked only after the suggestions arrived (the template shows first);
 * a failure just means "keep the template", so it is never retried.
 */
export function useSlotExplanation(body: SlotRequest | null) {
  return useQuery({
    queryKey: scheduleKeys.explanation(body ?? {}),
    queryFn: () => scheduleApi.explanation(body!),
    enabled: body !== null,
    staleTime: 5 * 60_000,
    retry: false,
  })
}
