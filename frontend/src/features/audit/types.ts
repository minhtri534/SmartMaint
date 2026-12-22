import type { Role } from '@/shared/types/role'

/** Mirrors backend Modules/Audit/Dtos. ERD: AuditLog (+ lookup tables AuditLogTargetType / AuditLogTargetOperation). */

// Same values as backend Entities/Core/AuditLog.cs (AuditTarget / AuditOperation, snake_case on the wire).
// 16/11: F1 added building … specialty and delete / retire on the backend; the page crashed on them.
export const AUDIT_TARGETS = [
  'account',
  'priority_level',
  'building',
  'floor',
  'room',
  'asset',
  'case_category',
  'asset_category',
  'asset_type',
  'manufacturer',
  'specialty',
  // 01/12: every role's actions are recorded
  'case',
  'maintenance_plan',
  'asset_change_list',
  'checklist',
] as const
export type AuditTarget = (typeof AUDIT_TARGETS)[number]

export const AUDIT_OPERATIONS = [
  'sign_in',
  // 22/12: BR-16, refused sign-ins, locks and own password changes
  'sign_in_failed',
  'account_locked',
  'change_password',
  'create',
  'update',
  'deactivate',
  'reactivate',
  'reset_password',
  'unlock',
  'delete',
  'retire',
  'action',
] as const
export type AuditOperation = (typeof AUDIT_OPERATIONS)[number]

export const TARGET_LABELS: Record<AuditTarget, string> = {
  account: 'Account',
  priority_level: 'SLA level',
  building: 'Building',
  floor: 'Floor',
  room: 'Room',
  asset: 'Asset',
  case_category: 'Fault category',
  asset_category: 'Asset category',
  asset_type: 'Asset type',
  manufacturer: 'Manufacturer',
  specialty: 'Specialty',
  case: 'Case',
  maintenance_plan: 'Maintenance plan',
  asset_change_list: 'Setup request',
  checklist: 'Checklist',
}

export const OPERATION_LABELS: Record<AuditOperation, string> = {
  sign_in: 'Sign-in',
  sign_in_failed: 'Failed sign-in',
  account_locked: 'Locked',
  change_password: 'Change password',
  create: 'Create',
  update: 'Update',
  deactivate: 'Deactivate',
  reactivate: 'Reactivate',
  reset_password: 'Reset password',
  unlock: 'Unlock',
  delete: 'Delete',
  retire: 'Retire',
  action: 'Step on',
}

export interface AuditRow {
  id: number
  occurredAt: string
  /** Who did it (01/12: any role). */
  actorId: number
  actorName: string
  actorRole: Role
  targetType: AuditTarget
  /** The id of the changed record (02/12); null on old rows that do not name it. */
  targetId: number | null
  operation: AuditOperation
  /** JSON of the record before / after the change. */
  oldValue: string | null
  newValue: string | null
}

export interface AuditPage {
  items: AuditRow[]
  page: number
  pageSize: number
  totalCount: number
}

export interface AuditFilters {
  targetType?: AuditTarget
  operation?: AuditOperation
  /** 01/12: only this role's actions. */
  role?: Role
  /** yyyy-MM-dd */
  from?: string
  to?: string
  oldestFirst?: boolean
  page: number
}
