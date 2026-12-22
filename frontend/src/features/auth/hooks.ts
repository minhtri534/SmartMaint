import { useMutation } from '@tanstack/react-query'
import { createContext, useContext } from 'react'
import type { ApiError } from '@/lib/api-error'
import { authApi } from './api'
import { markJustSignedIn } from './just-signed-in'
import type { LoginResponse, CurrentUser } from './types'

/** Realtime (01/12): the administrator deactivated the account or reset its password while it was signed in. */
export type SignOutReason =
  'manual' | 'session_expired' | 'account_deactivated' | 'password_reset' | 'password_changed'

export interface AuthContextValue {
  user: CurrentUser | null
  isLoading: boolean
  /** Signed in, but the account could not be loaded (server down, no network): the session is kept. */
  sessionError: ApiError | null
  retrySession: () => void
  signOutReason: SignOutReason | null
  /** Store the token + user returned by login / change-password. */
  acceptSession: (session: LoginResponse) => void
  signOut: (reason?: SignOutReason) => void
}

/** Filled by <AuthProvider>; read it with useAuth(). */
export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth must be used inside <AuthProvider>')
  return context
}

export function useLogin() {
  const { acceptSession } = useAuth()
  return useMutation({
    mutationFn: authApi.login,
    onSuccess: (session) => {
      markJustSignedIn()
      acceptSession(session)
    },
  })
}

export function useChangePassword() {
  const { acceptSession } = useAuth()
  return useMutation({ mutationFn: authApi.changePassword, onSuccess: acceptSession })
}
