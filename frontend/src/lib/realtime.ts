import { env } from './env'

/**
 * The realtime WebSocket (01/12, backend `Common/Realtime`). Plain browser WebSocket, no library:
 *   - connects to `<api>/api/realtime?access_token=<JWT>` (a browser WebSocket cannot send headers);
 *   - the server only pushes small JSON messages `{ type, data }` (see RealtimeTypes in the backend);
 *   - sends "ping" every 25 s so proxies keep the socket open; the server answers "pong";
 *   - reconnects by itself after a drop, waiting 1, 2, 5, 10, then 30 s.
 * Pages never use this directly: app/RealtimeBridge turns messages into query refreshes.
 */

export type RealtimeMessage =
  | { type: 'hello'; data: { userId: number } }
  | { type: 'pong'; data: null }
  | { type: 'notification'; data: { id: number; details: string; sentAt: string } }
  | { type: 'case.changed'; data: { id: number; code: string; status: string } }
  | { type: 'asset_change.changed'; data: { id: number; status: string } }
  | { type: 'session.ended'; data: { reason: 'account_deactivated' | 'password_reset' } }

export interface RealtimeHandlers {
  onMessage: (message: RealtimeMessage) => void
  /** Called on every successful (re)connect; `again` = after a drop, so the page may have missed changes. */
  onOpen?: (again: boolean) => void
}

const RETRY_DELAYS = [1_000, 2_000, 5_000, 10_000, 30_000]
const PING_EVERY = 25_000

/** The socket URL: the API origin (or this site in local dev, where Vite forwards /api) with ws:// or wss://. */
export function realtimeUrl(token: string): string {
  const base = env.apiBaseUrl || window.location.origin
  const url = new URL('/api/realtime', base)
  url.protocol = url.protocol === 'https:' ? 'wss:' : 'ws:'
  url.searchParams.set('access_token', token)
  return url.toString()
}

/**
 * Opens the socket and keeps it open until the returned function is called. The token is read again before each
 * (re)connect, so a new token (after a password change) is used; no token = stop.
 */
export function connectRealtime(
  getToken: () => string | null,
  handlers: RealtimeHandlers,
): () => void {
  let socket: WebSocket | null = null
  let ping: number | undefined
  let retry: number | undefined
  let attempts = 0
  let connectedBefore = false
  let stopped = false

  const open = () => {
    const token = getToken()
    if (!token || stopped) return
    socket = new WebSocket(realtimeUrl(token))

    socket.onopen = () => {
      attempts = 0
      handlers.onOpen?.(connectedBefore)
      connectedBefore = true
      ping = window.setInterval(
        () => socket?.readyState === WebSocket.OPEN && socket.send('ping'),
        PING_EVERY,
      )
    }

    socket.onmessage = (event) => {
      try {
        handlers.onMessage(JSON.parse(String(event.data)) as RealtimeMessage)
      } catch {
        // not JSON: ignore
      }
    }

    socket.onclose = () => {
      window.clearInterval(ping)
      if (stopped) return
      const delay = RETRY_DELAYS[Math.min(attempts, RETRY_DELAYS.length - 1)]
      attempts++
      retry = window.setTimeout(open, delay)
    }
  }

  open()

  return () => {
    stopped = true
    window.clearInterval(ping)
    window.clearTimeout(retry)
    socket?.close(1000, 'signed out')
  }
}
