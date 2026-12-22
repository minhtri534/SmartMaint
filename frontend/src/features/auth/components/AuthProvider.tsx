import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { paths } from '@/app/paths'
import { SESSION_CHANGED_EVENT, SESSION_EXPIRED_EVENT } from '@/lib/api-client'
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

  useEffect(() => {
    // The token is shared by all tabs. Another tab signed out: so does this one. Another tab signed in as someone else:
    // start again as that account, from its home (this page may belong to another role).
    const onChanged = () => {
      const change = tokenStorage.changedElsewhere()
      if (change === 'signed_out') signOut()
      if (change === 'other_account') window.location.replace(paths.home)
    }
    window.addEventListener('storage', onChanged)
    window.addEventListener(SESSION_CHANGED_EVENT, onChanged)
    return () => {
      window.removeEventListener('storage', onChanged)
      window.removeEventListener(SESSION_CHANGED_EVENT, onChanged)
    }
  }, [signOut])

  // A 401 signs out (above, hasToken = false); any other failure to load the account keeps the session and offers a retry.
  const { data: me, error: meError, isPending: mePending, refetch } = meQuery
  const sessionError = hasToken && !me ? meError : null
  const retrySession = useCallback(() => void refetch(), [refetch])

  const value = useMemo<AuthContextValue>(
    () => ({
      user: hasToken ? (me ?? null) : null,
      isLoading: hasToken && mePending,
      sessionError,
      retrySession,
      signOutReason,
      acceptSession,
      signOut,
    }),
    [hasToken, me, mePending, sessionError, retrySession, signOutReason, acceptSession, signOut],
  )

  return <AuthContext value={value}>{children}</AuthContext>
}
