import type { Role } from '@/shared/types/role'

/**
 * Mirrors backend Modules/Ai/Dtos/AiActivityDtos.cs. Leader 29/09: the Administrator sees only the metadata of AI
 * questions (who, when, role, feature, answered) — never the question or the answer.
 */

/** Same values as backend AiFeature (snake_case on the wire). */
export const AI_FEATURES = ['chat', 'case_request', 'technician_suggestion'] as const
export type AiFeature = (typeof AI_FEATURES)[number]

export const FEATURE_LABELS: Record<AiFeature, string> = {
  chat: 'Assistant chat',
  case_request: 'Request suggestion',
  technician_suggestion: 'Technician suggestion',
}

/** The roles that can use the AI (every role but the Administrator, Leader 16/11). */
export const AI_ROLES = [
  'customer',
  'staff',
  'technician',
  'manager',
] as const satisfies readonly Role[]

export interface AiActivityRow {
  id: number
  sentAt: string
  userId: number
  userName: string
  role: Role
  feature: AiFeature
  /** false: the AI was off, busy or timed out. */
  answered: boolean
}

export interface AiActivityPage {
  items: AiActivityRow[]
  page: number
  pageSize: number
  totalCount: number
}

export interface AiActivitySummary {
  total: number
  answered: number
  unanswered: number
  /** How many different people asked. */
  people: number
  byRole: Partial<Record<Role, number>>
  byFeature: Partial<Record<AiFeature, number>>
}

export interface AiActivityFilters {
  role?: Role
  feature?: AiFeature
  answered?: boolean
  /** yyyy-MM-dd */
  from?: string
  to?: string
  page: number
}
