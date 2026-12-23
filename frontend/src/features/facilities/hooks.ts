import { useQuery } from '@tanstack/react-query'
import { facilitiesApi, facilityKeys } from './api'

/** The floor plan image; asked again when its signed URL is close to its end (an hour). */
export function useFloorPlan(floorId: number | null) {
  return useQuery({
    queryKey: facilityKeys.floorPlan(floorId ?? 0),
    queryFn: () => facilitiesApi.floorPlan(floorId!),
    enabled: floorId !== null,
    staleTime: 45 * 60_000,
  })
}

export function useFacilityTree() {
  return useQuery({ queryKey: facilityKeys.tree, queryFn: facilitiesApi.tree })
}
