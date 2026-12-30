import { isAxiosError, type AxiosError, type InternalAxiosRequestConfig } from 'axios'
import { env } from './env'

/**
 * The free API host sleeps after 15 minutes without a request. While it wakes up (measured: 32 to 45 seconds) its proxy
 * answers 502 at once, without CORS headers, so the browser reports a network error. Requests that are safe to repeat
 * are sent again until the host answers or MAX_WAIT_MS has passed.
 */
const RETRY_EVERY_MS = 4_000
const MAX_WAIT_MS = 75_000

let deadline = 0
let waking = false
const listeners = new Set<() => void>()

function setWaking(next: boolean) {
  if (waking === next) return
  waking = next
  listeners.forEach((listener) => listener())
}

/** For useSyncExternalStore: is the web waiting for the host to wake up? */
export const hostWake = {
  subscribe(listener: () => void) {
    listeners.add(listener)
    return () => {
      listeners.delete(listener)
    }
  },
  isWaking: () => waking,
}

/** The API itself answered (any status), so it is awake. */
export function markAwake() {
  deadline = 0
  setWaking(false)
}

/** True when the failure looks like the sleeping host and the request can be repeated without doing anything twice. */
function isAsleep(error: unknown): error is AxiosError & { config: InternalAxiosRequestConfig } {
  if (!isAxiosError(error) || !error.config) return false
  const repeatable = error.config.method === 'get' || error.config.url === '/auth/login'
  const noAnswer = error.response
    ? error.response.status === 502 && !(error.response.data as { code?: string } | null)?.code
    : error.code === 'ERR_NETWORK' && navigator.onLine
  return repeatable && noAnswer
}

/** Waits a moment and returns the request to send again, or null when the error is final. */
export async function waitForHost(error: unknown): Promise<InternalAxiosRequestConfig | null> {
  if (!isAsleep(error)) {
    if (isAxiosError(error) && error.response && error.response.status !== 502) markAwake()
    return null
  }
  if (deadline === 0) deadline = Date.now() + MAX_WAIT_MS
  if (Date.now() >= deadline) {
    setWaking(false)
    return null
  }
  setWaking(true)
  await new Promise((resolve) => window.setTimeout(resolve, RETRY_EVERY_MS))
  return error.config
}

/** Called once when the web opens: a sleeping host starts to wake up while the user is still typing. */
export function wakeHost() {
  if (env.apiBaseUrl) void fetch(`${env.apiBaseUrl}/health`, { mode: 'no-cors' }).catch(() => {})
}
