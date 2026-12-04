import axios, { isAxiosError } from 'axios'
import { toApiError } from './api-error'
import { env } from './env'
import { tokenStorage } from './token-storage'

/** Fired when the API rejects the token (expired / invalid). AuthProvider listens and signs the user out. */
export const SESSION_EXPIRED_EVENT = 'smartmaint:session-expired'

/**
 * The single HTTP client. Feature code never imports axios directly: it calls functions in
 * features/<feature>/api.ts, which use this instance. Errors always reject as ApiError.
 */
export const apiClient = axios.create({
  baseURL: `${env.apiBaseUrl}/api`,
  headers: { 'Content-Type': 'application/json' },
  timeout: 30_000,
})

apiClient.interceptors.request.use((config) => {
  const token = tokenStorage.get()
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

apiClient.interceptors.response.use(
  (response) => response,
  async (error: unknown) => {
    // A file download (responseType "blob") gets its error as a Blob too: read the JSON inside (BM02 W4-03/04).
    if (isAxiosError(error) && error.response?.data instanceof Blob && error.response.data.type.includes('json')) {
      try {
        error.response.data = JSON.parse(await error.response.data.text())
      } catch {
        // not JSON after all: toApiError falls back to the HTTP status
      }
    }
    const apiError = toApiError(error)
    if (apiError.status === 401 && apiError.code !== 'auth.invalid_credentials') {
      window.dispatchEvent(new CustomEvent(SESSION_EXPIRED_EVENT, { detail: apiError.code }))
    }
    return Promise.reject(apiError)
  },
)
