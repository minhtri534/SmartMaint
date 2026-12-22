import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toApiError } from '@/lib/api-error'
import { assetChangeKeys, assetChangesApi } from './api'
import type { ChangeListSummary } from './types'

export function useChangeLists() {
  return useQuery({ queryKey: assetChangeKeys.list, queryFn: assetChangesApi.list })
}

export function useChangeList(id: number | null) {
  return useQuery({
    queryKey: assetChangeKeys.detail(id ?? 0),
    queryFn: () => assetChangesApi.get(id!),
    enabled: id !== null,
  })
}

/** The assets in service in an existing room (none for a room the list adds). */
export function useRoomAssets(roomId: number | null) {
  return useQuery({
    queryKey: assetChangeKeys.roomAssets(roomId ?? 0),
    queryFn: () => assetChangesApi.roomAssets(roomId!),
    enabled: roomId !== null,
  })
}

export function useAssetTypeOptions() {
  return useQuery({
    queryKey: assetChangeKeys.types,
    queryFn: assetChangesApi.types,
  })
}

export function useManufacturerOptions() {
  return useQuery({
    queryKey: assetChangeKeys.manufacturers,
    queryFn: assetChangesApi.manufacturers,
  })
}

/**
 * Every change list action refreshes the lists, and (an approval changes the building) the facility tree, the assets
 * the notifications and the maintenance plans. After a delete the deleted list leaves the cache first, so its page does not ask for it again.
 */
export function useChangeMutation<TVariables, TResult>(
  fn: (variables: TVariables) => Promise<TResult>,
  options: { deletes?: boolean } = {},
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: fn,
    // Offline: fail at once, so the page says it, instead of waiting without a word.
    networkMode: 'always',
    onSuccess: (_result, variables) => {
      if (options.deletes) {
        const { id } = variables as { id: number }
        queryClient.removeQueries({ queryKey: assetChangeKeys.detail(id) })
        queryClient.setQueryData<ChangeListSummary[]>(assetChangeKeys.list, (rows) =>
          rows?.filter((r) => r.id !== id),
        )
      }
      return Promise.all(
        // An approval also adds new assets to the running plans of their type ('maintenance').
        [assetChangeKeys.all, ['facilities'], ['assets'], ['notifications'], ['maintenance']].map(
          (queryKey) => queryClient.invalidateQueries({ queryKey }),
        ),
      )
    },
    // Refused because someone changed it meanwhile: show the list as it is now.
    onError: (error) => {
      if (toApiError(error).status === 409)
        void queryClient.invalidateQueries({ queryKey: assetChangeKeys.all })
    },
  })
}
