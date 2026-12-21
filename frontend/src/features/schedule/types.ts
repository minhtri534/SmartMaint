import type { CaseStatus } from '@/features/cases'

/** Council 21/12 (comment 7): what a calendar block is. Matches ScheduleBlockKind (ScheduleDtos.cs). */
export type BlockKind = 'repair' | 'preventive' | 'emergency'

export const BLOCK_KIND_LABELS: Record<BlockKind, string> = {
  repair: 'Repair',
  preventive: 'Preventive',
  emergency: 'Emergency',
}

/** GET /api/schedule: one job on the calendar. timed = false: a preventive job on its due day, time not set. */
export interface ScheduleBlock {
  caseId: number
  code: string
  /** null: a case outside the caller's buildings (only "busy" is shown). */
  title: string | null
  kind: BlockKind
  status: CaseStatus
  start: string
  end: string
  timed: boolean
  mine: boolean
}

export interface TechnicianSchedule {
  id: number
  fullName: string
  specialties: string[]
  bookedHours: number
  blocks: ScheduleBlock[]
}

export interface Schedule {
  from: string
  to: string
  technicians: TechnicianSchedule[]
}

/** POST /api/schedule/suggestions (and /api/ai/slot-explanation, same body). */
export interface SlotRequest {
  caseId?: number
  buildingId?: number
  specialtyId?: number
  durationHours?: number
  technicianId?: number
}

export interface SlotSuggestion {
  technicianId: number
  fullName: string
  start: string
  end: string
  fits: boolean
  weekHours: number
  /** Short template line, e.g. "HVAC · Free tomorrow 08:00 · 3 h this week". */
  reason: string
}

export interface SlotSuggestions {
  durationHours: number
  specialty: string | null
  suggestions: SlotSuggestion[]
}

/** The AI's one sentence on the first suggestion; shown only when technicianId + start match it. */
export interface SlotExplanation {
  available: boolean
  technicianId: number | null
  start: string | null
  sentence: string | null
}
