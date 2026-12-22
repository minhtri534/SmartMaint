import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { analyticsKeys } from '@/features/analytics'
import { assetChangeKeys } from '@/features/asset-changes'
import { assetKeys } from '@/features/assets'
import { useAuth } from '@/features/auth'
import { caseKeys } from '@/features/cases'
import { facilityKeys } from '@/features/facilities'
import { maintenanceKeys } from '@/features/maintenance'
import { notificationKeys } from '@/features/notifications'
import { scheduleKeys } from '@/features/schedule'
import { connectRealtime, type RealtimeMessage } from '@/lib/realtime'
import { tokenStorage } from '@/lib/token-storage'

/**
 * Keeps the realtime socket open while someone is signed in and turns each message into a refresh of the data it
 * touches (TanStack Query refetches what is on screen). The data itself always comes from the API, so the role
 * checks stay on the server. Renders nothing.
 */
export function RealtimeBridge() {
  const { user, signOut } = useAuth()
  const queryClient = useQueryClient()
  const userId = user?.id

  useEffect(() => {
    if (!userId) return

    const refresh = (...keys: (readonly unknown[])[]) =>
      keys.forEach((queryKey) => void queryClient.invalidateQueries({ queryKey }))

    const onMessage = (message: RealtimeMessage) => {
      switch (message.type) {
        case 'notification':
          refresh(notificationKeys.list)
          break
        case 'case.changed':
          // Lists, the open case, homes, statistics, a plan's work orders, the technicians' calendar.
          refresh(caseKeys.all, analyticsKeys.all, maintenanceKeys.all, scheduleKeys.all)
          break
        case 'asset_change.changed':
          // An approved list changes the floors, rooms and assets themselves, and adds new assets to running plans.
          refresh(
            assetChangeKeys.all,
            assetKeys.all,
            facilityKeys.tree,
            maintenanceKeys.all,
            caseKeys.buildings,
          )
          break
        case 'session.ended':
          signOut(message.data.reason)
          break
      }
    }

    // After a drop the page may have missed messages: refresh everything once.
    return connectRealtime(tokenStorage.get, {
      onMessage,
      onOpen: (again) => {
        if (again) void queryClient.invalidateQueries()
      },
    })
  }, [userId, queryClient, signOut])

  return null
}
