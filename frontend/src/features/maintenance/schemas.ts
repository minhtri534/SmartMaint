import type { UseFormSetError } from 'react-hook-form'
import { z } from 'zod'
import { applyFieldErrors } from '@/shared/utils/apply-field-errors'
import { ApiError, toApiError } from '@/lib/api-error'
import type { AssetOption } from './types'

/** Mirrors backend MaintenanceValidators. */

const upTo = (max: number) => `At most ${max} characters.`

/** A number typed in a text field, inside the API's limits. */
const within = (min: number, max: number) => (v: string) => Number(v) >= min && Number(v) <= max

export const checklistSchema = z.object({
  name: z.string().trim().min(3, 'At least 3 characters.').max(120, upTo(120)),
  description: z.string().trim().max(500, upTo(500)),
  tasks: z
    .array(
      z.object({ name: z.string().trim().min(3, 'At least 3 characters.').max(200, upTo(200)) }),
    )
    .min(1, 'Add at least one item.')
    .max(50, 'At most 50 items.'),
})
export type ChecklistFormValues = z.infer<typeof checklistSchema>

/**
 * One asset row of a trigger (Leader 01/12, like UpKeep's "Assets & Locations"): the location (room) first, then an
 * asset of that room, its start and end date, and its technician (opens once the row is complete; empty = assign each
 * work order). `location` is a key of the room, see locationKey.
 */
export const assetRowSchema = z
  .object({
    location: z.string().min(1, 'Choose a location.'),
    assetId: z.string().min(1, 'Choose an asset.'),
    startDate: z.string().min(1, 'Choose the start date.'),
    endDate: z.string().min(1, 'Choose the end date.'),
    technicianId: z.string(),
  })
  .refine((r) => r.startDate === '' || r.endDate === '' || r.endDate >= r.startDate, {
    path: ['endDate'],
    message: 'Not before the start date.',
  })
export type AssetRowValues = z.infer<typeof assetRowSchema>

/** A row is complete (and its technician can be chosen) once these four are filled. */
export const rowComplete = (
  r: Pick<AssetRowValues, 'location' | 'assetId' | 'startDate' | 'endDate'>,
) => r.location !== '' && r.assetId !== '' && r.startDate !== '' && r.endDate !== ''

/**
 * One trigger (meeting note 01/12, decision 21): the maintenance of one asset type (chosen first, Review 2): its
 * checklist, urgency, hours, how often, and its asset rows (each with its own dates and technician, Leader 01/12).
 */
export const triggerSchema = z
  .object({
    assetTypeId: z.string().min(1, 'Choose the asset type.'),
    checklistId: z.string().min(1, 'Choose a checklist.'),
    priority: z.enum(['emergency', 'high', 'normal', 'low']),
    estimatedHours: z
      .string()
      .regex(/^(\d{1,2}(\.\d{1,2})?)?$/, '0.25 to 24 hours.')
      .refine((v) => v === '' || within(0.25, 24)(v), '0.25 to 24 hours.'),
    frequency: z
      .string()
      .regex(/^\d{1,3}$/, '1 to 365.')
      .refine(within(1, 365), '1 to 365.'),
    frequencyType: z.enum(['day', 'week', 'month', 'year']),
    leadDays: z
      .string()
      .regex(/^\d{1,2}$/, '0 to 30 days.')
      .refine(within(0, 30), '0 to 30 days.'),
    rows: z.array(assetRowSchema).min(1, 'Add at least one asset.').max(100, 'At most 100 assets.'),
  })
  .superRefine((t, ctx) => {
    const seen = new Set<string>()
    t.rows.forEach((r, i) => {
      if (r.assetId === '') return
      if (seen.has(r.assetId)) {
        ctx.addIssue({
          code: 'custom',
          path: ['rows', i, 'assetId'],
          message: 'Already in another row.',
        })
      }
      seen.add(r.assetId)
    })
  })
export type TriggerFormValues = z.infer<typeof triggerSchema>

/**
 * Puts the API's field errors on the trigger's own fields: "trigger.EstimatedHours" (new plan) and "estimatedHours" ->
 * estimatedHours, "assets[2].EndDate" -> rows.2.endDate.
 */
export function applyTriggerErrors(error: unknown, setError: UseFormSetError<TriggerFormValues>) {
  const e = toApiError(error)
  const fieldErrors = Object.fromEntries(
    Object.entries(e.fieldErrors).map(([name, messages]) => [
      name
        .replace(/^trigger\./i, '')
        .replace(/^assets(\[(\d+)\])?/i, (_, __, i?: string) => (i ? `rows.${i}` : 'rows'))
        .replace(/(^|\.)([A-Z])/g, (part) => part.toLowerCase()),
      messages,
    ]),
  )
  return applyFieldErrors(new ApiError(e.status, e.code, e.message, fieldErrors), setError)
}

/**
 * The rows outside the plan's dates (the API refuses them): their index and which date. Used by both trigger forms.
 */
export function rowsOutsidePlan(rows: AssetRowValues[], start: string, end: string) {
  const out: { index: number; field: 'startDate' | 'endDate'; message: string }[] = []
  rows.forEach((r, index) => {
    if (start && r.startDate && r.startDate < start)
      out.push({ index, field: 'startDate', message: 'Before the plan starts.' })
    if (end && r.endDate && r.endDate > end)
      out.push({ index, field: 'endDate', message: 'After the plan ends.' })
  })
  return out
}

/** The plan itself: title, description, start and end date. */
const planFields = z.object({
  name: z.string().trim().min(3, 'At least 3 characters.').max(120, upTo(120)),
  description: z.string().trim().max(500, upTo(500)),
  startDate: z.string().min(1, 'Choose the start date.'),
  endDate: z.string(),
  autoAddAssets: z.boolean(),
})

export const planSchema = planFields.refine(
  (p) => p.endDate === '' || p.startDate === '' || p.endDate >= p.startDate,
  { path: ['endDate'], message: 'Not before the start date.' },
)
export type PlanFormValues = z.infer<typeof planSchema>

export const NEW_TRIGGER: TriggerFormValues = {
  assetTypeId: '',
  checklistId: '',
  priority: 'normal',
  estimatedHours: '',
  frequency: '1',
  frequencyType: 'month',
  leadDays: '3',
  rows: [],
}

/** A new, empty asset row with the plan's dates filled in (Leader 01/12: the end date defaults to the plan's end). */
export function newRow(
  start: string,
  end: string,
  patch: Partial<AssetRowValues> = {},
): AssetRowValues {
  return { location: '', assetId: '', startDate: start, endDate: end, technicianId: '', ...patch }
}

/** The form values to the API body. */
export function toTriggerRequest(t: TriggerFormValues) {
  return {
    assetTypeId: Number(t.assetTypeId),
    checklistId: Number(t.checklistId),
    priority: t.priority,
    estimatedHours: t.estimatedHours === '' ? null : Number(t.estimatedHours),
    frequency: Number(t.frequency),
    frequencyType: t.frequencyType,
    leadDays: Number(t.leadDays),
    assets: t.rows.map((r) => ({
      assetId: Number(r.assetId),
      technicianId: r.technicianId === '' ? null : Number(r.technicianId),
      startDate: r.startDate,
      endDate: r.endDate,
    })),
  }
}

export const rejectPlanSchema = z.object({
  reason: z.string().trim().min(10, 'At least 10 characters.').max(500, upTo(500)),
})
export type RejectPlanValues = z.infer<typeof rejectPlanSchema>

/** One room as a key: the assets list gives building, floor and room names, not a room id. */
export function locationKey(a: AssetOption) {
  return `${a.location.buildingId}|${a.location.floorName}|${a.location.roomName}`
}
