import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Navigate, useLocation, useNavigate, type Location } from 'react-router'
import { paths } from '@/app/paths'
import { Alert, Button, Icon, TextField } from '@/shared/ui'
import { applyFieldErrors } from '@/shared/utils/apply-field-errors'
import { useAuth, useLogin } from '../hooks'
import { lastAccount } from '../last-account'
import { loginSchema, type LoginFormValues } from '../schemas'

/**
 * AUTH-01 — SAMPLE PAGE. Every page follows this shape:
 *   zod schema (schemas.ts) -> react-hook-form -> mutation/query hook (hooks.ts) -> api function (api.ts)
 *   server field errors -> applyFieldErrors; other errors -> <Alert> by error.code
 */
export function LoginPage() {
  const { user, signOutReason } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const from = (location.state as { from?: Location } | null)?.from?.pathname ?? paths.home
  // Back to the page the user was on, unless another account signed out there: that page may be another role's (403).
  const targetFor = (accountId: number) => (lastAccount.wasAnother(accountId) ? paths.home : from)
  const login = useLogin()

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<LoginFormValues>({ resolver: zodResolver(loginSchema) })

  if (user) return <Navigate to={targetFor(user.id)} replace />

  const onSubmit = handleSubmit((values) =>
    login.mutate(values, {
      onSuccess: (session) => navigate(targetFor(session.user.id), { replace: true }),
      onError: (error) => applyFieldErrors(error, setError),
    }),
  )

  const showGenericError = login.error && Object.keys(login.error.fieldErrors).length === 0

  return (
    // AuthLayout already puts the page on the white sheet, so no card here.
    <div className="w-full">
      <h1 className="text-[28px] leading-tight font-bold tracking-[-0.025em]">Sign in</h1>

      <form onSubmit={onSubmit} noValidate className="mt-6 flex flex-col gap-4">
        {signOutReason === 'session_expired' && !login.error && (
          <Alert tone="info">Session expired. Sign in again.</Alert>
        )}
        {signOutReason === 'account_deactivated' && !login.error && (
          <Alert tone="info">Your account was deactivated.</Alert>
        )}
        {signOutReason === 'password_reset' && !login.error && (
          <Alert tone="info">Password reset. Sign in with the temporary one.</Alert>
        )}
        {signOutReason === 'password_changed' && !login.error && (
          <Alert tone="info">Password changed. Sign in with the new one.</Alert>
        )}
        {showGenericError && <Alert>{login.error.message}</Alert>}

        <TextField
          label="E-mail"
          type="text"
          autoComplete="username"
          inputMode="email"
          autoFocus
          error={errors.login?.message}
          {...register('login')}
        />
        <TextField
          label="Password"
          type="password"
          autoComplete="current-password"
          error={errors.password?.message}
          {...register('password')}
        />
        <Button type="submit" variant="primary" loading={login.isPending} className="mt-2 h-10">
          Sign in
        </Button>
      </form>
      {/* No self-service reset (accounts are made by the Administrator, AUTH-04 changes it after a reset). */}
      <p className="text-muted mt-6 flex items-center gap-1.5 text-xs">
        <Icon name="key" className="size-3.5" />
        Forgot it? Ask your Administrator.
      </p>
    </div>
  )
}
