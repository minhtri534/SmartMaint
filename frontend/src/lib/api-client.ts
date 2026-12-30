import axios, { isAxiosError } from 'axios'
import { ApiError, toApiError } from './api-error'
import { env } from './env'
import { markAwake, waitForHost } from './host-wake'
import { tokenStorage } from './token-storage'

/** Fired when the API rejects the token (expired / invalid). AuthProvider listens and signs the user out. */
export const SESSION_EXPIRED_EVENT = 'smartmaint:session-expired'

/** Fired when another tab signed out or signed in as someone else. AuthProvider listens. */
export const SESSION_CHANGED_EVENT = 'smartmaint:session-changed'

/**
 * The single HTTP client. Feature code never imports axios directly: it calls functions in
 * features/<feature>/api.ts, which use this instance. Errors always reject as ApiError.
 */
export const apiClient = axios.create({
  baseURL: `${env.apiBaseUrl}/api`,
  headers: { 'Content-Type': 'application/json' },
  // The free API host sleeps when nobody uses it and needs up to a minute to wake up.
  timeout: 90_000,
})

apiClient.interceptors.request.use((config) => {
  // The token is shared by all tabs: never send this tab's form as the account another tab signed in with.
  if (tokenStorage.changedElsewhere()) {
    window.dispatchEvent(new Event(SESSION_CHANGED_EVENT))
    throw new ApiError(0, 'session.changed', 'You signed in or out in another tab. Not sent.')
  }
  const token = tokenStorage.get()
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

apiClient.interceptors.response.use(
  (response) => {
    markAwake()
    return response
  },
  async (error: unknown) => {
    const again = await waitForHost(error)
    if (again) return apiClient.request(again)
    // A file download (responseType "blob") gets its error as a Blob too: read the JSON inside (BM02 W4-03/04).
    if (
      isAxiosError(error) &&
      error.response?.data instanceof Blob &&
      error.response.data.type.includes('json')
    ) {
      try {
        error.response.data = JSON.parse(await error.response.data.text())
      } catch {
        // not JSON after all: toApiError falls back to the HTTP status
      }
    }
    const apiError = toApiError(error)
    // A late answer to a token replaced meanwhile (password changed, signed in again) says nothing about the new one.
    const sent = isAxiosError(error) ? error.config?.headers.Authorization : undefined
    const replaced = sent !== undefined && sent !== `Bearer ${tokenStorage.get()}`
    if (apiError.status === 401 && apiError.code !== 'auth.invalid_credentials' && !replaced) {
      window.dispatchEvent(new CustomEvent(SESSION_EXPIRED_EVENT, { detail: apiError.code }))
    }
    return Promise.reject(apiError)
  },
)
