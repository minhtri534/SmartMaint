import { z } from 'zod'

/** Mirrors backend MaintenanceValidators. */

export const checklistSchema = z.object({
  name: z.string().trim().min(3, 'At least 3 characters.').max(120),
  description: z.string().trim().max(500),
  tasks: z
    .array(z.object({ name: z.string().trim().min(3, 'At least 3 characters.').max(200) }))
    .min(1, 'Add at least one item.')
    .max(50),
})
export type ChecklistFormValues = z.infer<typeof checklistSchema>

/**
 * One trigger (meeting note 01/12, decision 21): the maintenance of one kind of asset: its checklist, urgency, hours,
 * how often, its first due day and its assets (one technician for all of them).
 */
export const triggerSchema = z.object({
  checklistId: z.string().min(1, 'Choose a checklist.'),
  priority: z.enum(['emergency', 'high', 'normal', 'low']),
  estimatedHours: z.string().regex(/^(\d{1,2}(\.\d{1,2})?)?$/, 'Hours, e.g. 1.5.'),
  frequency: z.string().regex(/^\d{1,3}$/, '1 to 365.'),
  frequencyType: z.enum(['day', 'week', 'month', 'year']),
  leadDays: z.string().regex(/^\d{1,2}$/, '0 to 30 days.'),
  startDate: z.string().min(1, 'Choose the first due day.'),
  technicianId: z.string(),
  assetIds: z.array(z.string()).min(1, 'Choose at least one asset.'),
})
export type TriggerFormValues = z.infer<typeof triggerSchema>

/** The plan itself: title, description, start and end date. */
const planFields = z.object({
  name: z.string().trim().min(3, 'At least 3 characters.').max(120),
  description: z.string().trim().max(500),
  startDate: z.string().min(1, 'Choose the start date.'),
  endDate: z.string(),
})

export const planSchema = planFields.refine(
  (p) => p.endDate === '' || p.startDate === '' || p.endDate >= p.startDate,
  { path: ['endDate'], message: 'Not before the start date.' },
)
export type PlanFormValues = z.infer<typeof planSchema>

export const NEW_TRIGGER: TriggerFormValues = {
  checklistId: '',
  priority: 'normal',
  estimatedHours: '',
  frequency: '1',
  frequencyType: 'month',
  leadDays: '3',
  startDate: '',
  technicianId: '',
  assetIds: [],
}

/** The form values to the API body. */
export function toTriggerRequest(t: TriggerFormValues) {
  return {
    checklistId: Number(t.checklistId),
    priority: t.priority,
    estimatedHours: t.estimatedHours === '' ? null : Number(t.estimatedHours),
    frequency: Number(t.frequency),
    frequencyType: t.frequencyType,
    leadDays: Number(t.leadDays),
    startDate: t.startDate,
    assets: t.assetIds.map((assetId) => ({
      assetId: Number(assetId),
      technicianId: t.technicianId === '' ? null : Number(t.technicianId),
    })),
  }
}

export const rejectPlanSchema = z.object({
  reason: z.string().trim().min(10, 'At least 10 characters.').max(500),
})
export type RejectPlanValues = z.infer<typeof rejectPlanSchema>
