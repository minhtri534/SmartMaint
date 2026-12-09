import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { SESSION_EXPIRED_EVENT } from '@/lib/api-client'
import { tokenStorage } from '@/lib/token-storage'
import { authApi, authKeys } from '../api'
import { AuthContext, type AuthContextValue, type SignOutReason } from '../hooks'
import { lastAccount } from '../last-account'
import type { CurrentUser, LoginResponse } from '../types'

/** Owns the session: token in storage, current user in the query cache (key authKeys.me). */
export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const [hasToken, setHasToken] = useState(() => tokenStorage.get() !== null)
  const [signOutReason, setSignOutReason] = useState<SignOutReason | null>(null)

  const meQuery = useQuery({ queryKey: authKeys.me, queryFn: authApi.me, enabled: hasToken })

  const acceptSession = useCallback(
    (session: LoginResponse) => {
      tokenStorage.set(session.accessToken)
      queryClient.setQueryData(authKeys.me, session.user)
      setSignOutReason(null)
      setHasToken(true)
    },
    [queryClient],
  )

  const signOut = useCallback(
    (reason: SignOutReason = 'manual') => {
      const leaving = queryClient.getQueryData<CurrentUser>(authKeys.me)
      if (leaving) lastAccount.remember(leaving.id)
      tokenStorage.clear()
      queryClient.clear()
      setSignOutReason(reason)
      setHasToken(false)
    },
    [queryClient],
  )

  useEffect(() => {
    // Security step 5 (04/12): the API refuses a token whose account was deactivated, or whose password was reset or
    // changed since it was issued, with these codes; any other 401 is an expired session.
    const reasons: Record<string, SignOutReason> = {
      'auth.account_deactivated': 'account_deactivated',
      'auth.password_reset': 'password_reset',
      'auth.password_changed': 'password_changed',
    }
    const onExpired = (event: Event) =>
      signOut(reasons[(event as CustomEvent<string>).detail] ?? 'session_expired')
    window.addEventListener(SESSION_EXPIRED_EVENT, onExpired)
    return () => window.removeEventListener(SESSION_EXPIRED_EVENT, onExpired)
  }, [signOut])

  const value = useMemo<AuthContextValue>(
    () => ({
      user: hasToken ? (meQuery.data ?? null) : null,
      isLoading: hasToken && meQuery.isPending,
      signOutReason,
      acceptSession,
      signOut,
    }),
    [hasToken, meQuery.data, meQuery.isPending, signOutReason, acceptSession, signOut],
  )

  return <AuthContext value={value}>{children}</AuthContext>
}
