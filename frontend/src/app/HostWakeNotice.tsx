import { useSyncExternalStore } from 'react'
import { hostWake } from '@/lib/host-wake'
import { Alert } from '@/shared/ui'

/** One quiet line while the sleeping API host wakes up; gone as soon as it answers. */
export function HostWakeNotice() {
  const waking = useSyncExternalStore(hostWake.subscribe, hostWake.isWaking)
  if (!waking) return null
  return (
    <div className="fixed inset-x-0 bottom-6 z-50 flex justify-center px-4">
      <Alert tone="info">Starting the server, up to a minute.</Alert>
    </div>
  )
}
