import { useQuery } from '@tanstack/react-query'
import { notificationKeys, notificationsApi } from './api'

/**
 * New notifications arrive over the realtime socket (app/RealtimeBridge refreshes this list), so a new event shows up
 * at once (SRS 3.4.2). A slow poll stays as a safety net if the socket cannot connect (e.g. a strict proxy).
 */
export function useNotifications() {
  return useQuery({
    queryKey: notificationKeys.list,
    queryFn: notificationsApi.list,
    refetchInterval: 5 * 60_000,
  })
}
