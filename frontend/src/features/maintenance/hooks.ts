import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toApiError } from '@/lib/api-error'
import { maintenanceApi, maintenanceKeys } from './api'

export function useChecklists() {
  return useQuery({ queryKey: maintenanceKeys.checklists, queryFn: maintenanceApi.checklists })
}

export function usePlans() {
  return useQuery({ queryKey: maintenanceKeys.plans, queryFn: maintenanceApi.plans })
}

export function usePlan(id: number, enabled = true) {
  return useQuery({
    queryKey: maintenanceKeys.plan(id),
    queryFn: () => maintenanceApi.plan(id),
    enabled,
  })
}

export function usePlanWorkOrders(id: number) {
  return useQuery({
    queryKey: maintenanceKeys.workOrders(id),
    queryFn: () => maintenanceApi.workOrders(id),
  })
}

/** The types a plan may use: lots (bulk types) are left out, the API refuses them in a plan. */
export function useAssetTypeOptions() {
  return useQuery({
    queryKey: maintenanceKeys.assetTypes,
    queryFn: maintenanceApi.assetTypes,
    select: (types) => types.filter((t) => t.tracking !== 'bulk'),
  })
}

/** The assets of one type ('' = no type chosen yet: nothing is loaded). */
export function usePlanAssets(typeId: string) {
  return useQuery({
    queryKey: maintenanceKeys.assets(typeId),
    queryFn: () => maintenanceApi.assets(typeId),
    enabled: typeId !== '',
  })
}

export function useTechnicianOptions() {
  return useQuery({ queryKey: maintenanceKeys.technicians, queryFn: maintenanceApi.technicians })
}

/** Every F2 change refreshes plans, checklists, notifications and the cases (work orders) lists. */
export function useMaintenanceMutation<TVariables, TResult>(
  fn: (variables: TVariables) => Promise<TResult>,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: maintenanceKeys.all }),
        queryClient.invalidateQueries({ queryKey: ['cases'] }),
      ]),
    // Someone changed the plan meanwhile: load it, so the page behind the dialog shows what it is now. An open form keeps
    // what was typed and the version it was opened with.
    onError: (error) => {
      if (toApiError(error).code === 'data.changed')
        void queryClient.invalidateQueries({ queryKey: maintenanceKeys.all })
    },
  })
}
