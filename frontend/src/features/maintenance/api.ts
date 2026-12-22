import { apiClient } from '@/lib/api-client'
import type {
  AssetOption,
  AssetTypeOption,
  Checklist,
  ChecklistRequest,
  NewPlanRequest,
  PlanDetail,
  PlanRequest,
  PlanSummary,
  PlanWorkOrder,
  TechnicianOption,
  TriggerRequest,
} from './types'

type Id = { id: number }

/** One function per endpoint of MaintenanceController (+ reference data for the forms). */
export const maintenanceApi = {
  /** GET /api/maintenance/checklists */
  checklists: () => apiClient.get<Checklist[]>('/maintenance/checklists').then((r) => r.data),
  /** POST / PUT /api/maintenance/checklists[/{id}] — Staff */
  saveChecklist: ({ id, ...body }: { id: number | null } & ChecklistRequest) =>
    (id === null
      ? apiClient.post<Checklist>('/maintenance/checklists', body)
      : apiClient.put<Checklist>(`/maintenance/checklists/${id}`, body)
    ).then((r) => r.data),
  /** DELETE /api/maintenance/checklists/{id} */
  deleteChecklist: ({ id }: Id) =>
    apiClient.delete(`/maintenance/checklists/${id}`).then(() => undefined),

  /** GET /api/maintenance/plans — PM-01 */
  plans: () => apiClient.get<PlanSummary[]>('/maintenance/plans').then((r) => r.data),
  /** GET /api/maintenance/plans/{id} — PM-03 */
  plan: (id: number) => apiClient.get<PlanDetail>(`/maintenance/plans/${id}`).then((r) => r.data),
  /** GET /api/maintenance/plans/{id}/work-orders — the "Work orders" tab */
  workOrders: (id: number) =>
    apiClient.get<PlanWorkOrder[]>(`/maintenance/plans/${id}/work-orders`).then((r) => r.data),
  /** POST /api/maintenance/plans — PM-02, Staff: the plan and its first trigger */
  createPlan: (body: NewPlanRequest) =>
    apiClient.post<PlanDetail>('/maintenance/plans', body).then((r) => r.data),
  /** PUT /api/maintenance/plans/{id} — Staff, the plan only (back to approval, unless only the end date moved) */
  updatePlan: ({ id, ...body }: Id & PlanRequest) =>
    apiClient.put<PlanDetail>(`/maintenance/plans/${id}`, body).then((r) => r.data),
  /** POST /api/maintenance/plans/{id}/triggers — Staff (back to approval) */
  addTrigger: ({ id, ...body }: Id & TriggerRequest) =>
    apiClient.post<PlanDetail>(`/maintenance/plans/${id}/triggers`, body).then((r) => r.data),
  /** PUT /api/maintenance/plans/{id}/triggers/{triggerId} — Staff (back to approval) */
  updateTrigger: ({ id, triggerId, ...body }: Id & { triggerId: number } & TriggerRequest) =>
    apiClient
      .put<PlanDetail>(`/maintenance/plans/${id}/triggers/${triggerId}`, body)
      .then((r) => r.data),
  /** DELETE /api/maintenance/plans/{id}/triggers/{triggerId} — Staff */
  deleteTrigger: ({ id, triggerId, version }: Id & { triggerId: number; version: number }) =>
    apiClient
      .delete<PlanDetail>(`/maintenance/plans/${id}/triggers/${triggerId}`, { params: { version } })
      .then((r) => r.data),
  /** POST /api/maintenance/plans/{id}/approve — Manager */
  approve: ({ id, version }: Id & { version: number }) =>
    apiClient.post<PlanDetail>(`/maintenance/plans/${id}/approve`, { version }).then((r) => r.data),
  /** POST /api/maintenance/plans/{id}/reject — Manager */
  reject: ({ id, ...body }: Id & { reason: string; version: number }) =>
    apiClient.post<PlanDetail>(`/maintenance/plans/${id}/reject`, body).then((r) => r.data),
  /** POST /api/maintenance/plans/{id}/pause | resume | archive — Staff */
  pause: ({ id }: Id) =>
    apiClient.post<PlanDetail>(`/maintenance/plans/${id}/pause`).then((r) => r.data),
  resume: ({ id }: Id) =>
    apiClient.post<PlanDetail>(`/maintenance/plans/${id}/resume`).then((r) => r.data),
  archive: ({ id }: Id) =>
    apiClient.post<PlanDetail>(`/maintenance/plans/${id}/archive`).then((r) => r.data),

  /** GET /api/asset-types */
  assetTypes: () => apiClient.get<AssetTypeOption[]>('/asset-types').then((r) => r.data),
  /** GET /api/asset-register?typeId= (the caller's buildings) */
  assets: (typeId: string) =>
    apiClient
      .get<{ items: AssetOption[] }>('/asset-register', {
        params: { page: 1, pageSize: 100, typeId },
      })
      .then((r) => r.data.items),
  /** GET /api/technicians */
  technicians: () => apiClient.get<TechnicianOption[]>('/technicians').then((r) => r.data),
}

export const maintenanceKeys = {
  all: ['maintenance'] as const,
  checklists: ['maintenance', 'checklists'] as const,
  plans: ['maintenance', 'plans'] as const,
  plan: (id: number) => ['maintenance', 'plan', id] as const,
  workOrders: (id: number) => ['maintenance', 'plan', id, 'work-orders'] as const,
  assetTypes: ['maintenance', 'ref', 'asset-types'] as const,
  assets: (typeId: string) => ['maintenance', 'ref', 'assets', typeId] as const,
  technicians: ['maintenance', 'ref', 'technicians'] as const,
}
