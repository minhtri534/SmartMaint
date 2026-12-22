import type { CaseStatus } from '@/features/cases'

/** Mirrors backend Modules/Maintenance/Dtos (F2). Like UpKeep. Meeting note 01/12 (decision 21): the plan holds its
 * title, description, start and end date; each trigger holds the maintenance of one asset type: checklist, urgency,
 * hours, how often and its asset rows (Leader 01/12: each row has its own start, end and technician). */

export type FrequencyUnit = 'day' | 'week' | 'month' | 'year'
export const FREQUENCY_UNITS: FrequencyUnit[] = ['day', 'week', 'month', 'year']
export const FREQUENCY_LABELS: Record<FrequencyUnit, string> = {
  day: 'day(s)',
  week: 'week(s)',
  month: 'month(s)',
  year: 'year(s)',
}

/** ERD: TriggerStatuses. "Expired" is not a status: a running or paused plan whose triggers all passed their end day. */
export type PlanStatus = 'pending_approval' | 'active' | 'rejected' | 'paused' | 'archived'
export const PLAN_STATUS_LABELS: Record<PlanStatus, string> = {
  pending_approval: 'Waiting for approval',
  active: 'Running',
  rejected: 'Rejected',
  paused: 'Paused',
  archived: 'Archived',
}

export type PlanAction = 'edit' | 'approve' | 'reject' | 'pause' | 'resume' | 'archive'
export type Urgency = 'emergency' | 'high' | 'normal' | 'low'

export interface PersonRef {
  id: number
  fullName: string
}

/** ERD: CaseChecklists + ChecklistTasks. */
export interface Checklist {
  id: number
  name: string
  description: string | null
  tasks: { id: number; name: string }[]
  usedByPlans: number
  /** A plan running or waiting for approval uses it: it can be copied, not edited. */
  locked: boolean
}

export interface ChecklistRequest {
  name: string
  description: string | null
  tasks: { name: string }[]
}

export interface PlanEvery {
  frequency: number
  frequencyType: FrequencyUnit
}

/** ERD: MaintenanceWorkOrderAssets. */
export interface PlanAsset {
  assetId: number
  assetName: string
  roomName: string
  technician: PersonRef | null
  /** yyyy-MM-dd */
  startDate: string
  /** yyyy-MM-dd; empty only on rows made before 01/12 (they end with the plan). */
  endDate: string | null
  lastDueDate: string | null
  nextDueDate: string | null
  isRetired: boolean
  /** Council 21/12: the asset joined the plan on its own when it was approved. */
  autoAdded: boolean
}

/** ERD: MaintenanceWorkOrderDetails — one trigger of a plan. */
export interface PlanTrigger extends PlanEvery {
  id: number
  /** Every asset of the trigger is of this type (Review 2). */
  assetTypeId: number
  assetTypeName: string
  checklistId: number
  checklistName: string
  checklistItems: number
  estimatedHours: number | null
  priority: Urgency
  leadDays: number
  /** The earliest start of its asset rows, yyyy-MM-dd. */
  startDate: string
  nextDueDate: string | null
  /** The plan has an end date and no due day is left before it. */
  expired: boolean
  workOrderCount: number
  assets: PlanAsset[]
}

export interface PlanSummary {
  id: number
  name: string
  status: PlanStatus
  /** Running or paused, but every trigger passed its end day: nothing is made until an end day moves later. */
  expired: boolean
  every: PlanEvery[]
  buildingId: number
  buildingName: string
  assetCount: number
  nextDueDate: string | null
  staff: PersonRef
  approvingManager: PersonRef | null
  /** yyyy-MM-dd: every asset row's start and end lie between these. */
  startDate: string
  /** Empty: no end. Moving it later extends a running plan. */
  endDate: string | null
  /** Council 21/12: new assets of its types, approved in its building, join it on their own. */
  autoAddAssets: boolean
}

export interface PlanDetail extends PlanSummary {
  description: string | null
  rejectReason: string | null
  createdAt: string
  lastPaused: string | null
  lastTriggered: string | null
  archivedAt: string | null
  triggers: PlanTrigger[]
  workOrderCount: number
  allowedActions: PlanAction[]
  /** Sent back with an edit, approve or reject: the API answers 409 when the plan changed since it was read. */
  version: number
}

/** A work order the plan made (a case). */
export interface PlanWorkOrder {
  id: number
  code: string
  triggerId: number
  assetName: string
  technicianName: string | null
  status: CaseStatus
  dueAt: string | null
  closedAt: string | null
}

export interface TriggerRequest {
  assetTypeId: number
  checklistId: number
  priority: Urgency
  estimatedHours: number | null
  frequency: number
  frequencyType: FrequencyUnit
  leadDays: number
  /** The plan version the form was opened with. */
  version?: number
  /** Leader 01/12: each asset row has its own start, end and technician. */
  assets: { assetId: number; technicianId: number | null; startDate: string; endDate: string }[]
}

/** The plan itself. */
export interface PlanRequest {
  name: string
  description: string | null
  startDate: string
  endDate: string | null
  /** Council 21/12. Empty keeps it as it is (on for a new plan); switching it alone keeps the approval. */
  autoAddAssets?: boolean
  /** The plan version the form was opened with. */
  version?: number
}

/** A new plan: the plan and its first trigger. */
export interface NewPlanRequest extends PlanRequest {
  trigger: TriggerRequest
}

export const URGENCY_LABELS: Record<Urgency, string> = {
  emergency: 'Emergency',
  high: 'High',
  normal: 'Normal',
  low: 'Low',
}

/** Reference data for the plan form (the staff member's own buildings). */
export interface AssetOption {
  id: number
  name: string
  location: { buildingId: number; buildingName: string; floorName: string; roomName: string }
}

export interface AssetTypeOption {
  id: number
  name: string
  categoryName: string
  /** Council 21/12: 'bulk' = kept as lots, which cannot be in a maintenance plan. */
  tracking?: 'item' | 'bulk'
}

export interface TechnicianOption {
  id: number
  fullName: string
  openCases: number
}

/** "Every month", "Every 3 months". */
export function everyText(frequency: number, unit: FrequencyUnit) {
  return frequency === 1 ? `Every ${unit}` : `Every ${frequency} ${unit}s`
}

/** "Every month, every 3 months". */
export function everyListText(every: PlanEvery[]) {
  return every
    .map((e, i) => {
      const text = everyText(e.frequency, e.frequencyType)
      return i === 0 ? text : text.toLowerCase()
    })
    .join(', ')
}

const UNIT_SHORT: Record<FrequencyUnit, string> = { day: 'd', week: 'w', month: 'mo', year: 'y' }

/** "1mo", "3mo · 1y": how often, short enough for a pill. */
export function everyShort(every: PlanEvery[]) {
  return every.map((e) => `${e.frequency}${UNIT_SHORT[e.frequencyType]}`).join(' · ')
}
