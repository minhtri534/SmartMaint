import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { paths } from '@/app/paths'
import type { Role } from '@/shared/types/role'
import { Button, FullPageSpinner } from '@/shared/ui'
import { useAuth } from '../hooks'

interface RequireAuthProps {
  /** Omit = any signed-in role. The API enforces the same rule with [AuthorizeRoles]. */
  roles?: readonly Role[]
  children: ReactNode
}

/** Route guard. Wrap a route element; never check roles by hand inside pages. */
export function RequireAuth({ roles, children }: RequireAuthProps) {
  const { user, isLoading, sessionError, retrySession, signOut } = useAuth()
  const location = useLocation()

  if (isLoading) return <FullPageSpinner />
  if (sessionError) {
    // The API is restarting or the network dropped: still signed in, so not the sign-in page.
    return (
      <div className="flex h-full flex-col items-center justify-center gap-3 p-6 text-center">
        <h1 className="text-2xl font-semibold">Can't load your account</h1>
        <p className="text-muted max-w-md text-sm">{sessionError.message}</p>
        <div className="mt-2 flex gap-2">
          <Button variant="ghost" onClick={() => signOut()}>
            Sign out
          </Button>
          <Button variant="primary" onClick={retrySession}>
            Retry
          </Button>
        </div>
      </div>
    )
  }
  if (!user) return <Navigate to={paths.login} replace state={{ from: location }} />
  if (user.mustChangePassword && location.pathname !== paths.changePassword) {
    return <Navigate to={paths.changePassword} replace />
  }
  if (roles && !roles.includes(user.role)) return <Navigate to={paths.forbidden} replace />

  return children
}
