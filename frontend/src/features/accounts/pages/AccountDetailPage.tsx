import { useState, type ReactNode } from 'react'
import { useNavigate, useParams } from 'react-router'
import { accountEditPath, paths } from '@/app/paths'
import { TreePill } from '@/features/facilities'
import { ROLE_LABELS } from '@/shared/types/role'
import {
  Badge,
  Button,
  Card,
  CardHeader,
  ConfirmDialog,
  ErrorBlock,
  Icon,
  type IconName,
  LinkButton,
  LoadingBlock,
  PageHeader,
} from '@/shared/ui'
import { formatDateTime, formatRelative } from '@/shared/utils/format'
import { accountsApi } from '../api'
import { AccountStatusBadge, RoleMark } from '../components/AccountBadges'
import { ROLE_ICONS } from '../role-icon'
import { TemporaryPasswordDialog } from '../components/TemporaryPasswordDialog'
import { useAccount, useAccountMutation } from '../hooks'
import type { AccountAction, AccountDetail } from '../types'

/** ADM-04 User detail + DLG-16 account actions. The buttons are the server's allowedActions. */
export function AccountDetailPage() {
  const { id } = useParams()
  const account = useAccount(Number(id))

  if (account.isPending) return <LoadingBlock rows={5} />
  if (account.error)
    return (
      <ErrorBlock
        what="the account"
        message={account.error.message}
        onRetry={() => void account.refetch()}
      />
    )
  return <AccountView a={account.data} />
}

type Confirm = Extract<
  AccountAction,
  'deactivate' | 'reactivate' | 'reset_password' | 'unlock' | 'delete'
>

const CONFIRMS: Record<Confirm, { title: string; text: string; label: string }> = {
  deactivate: {
    title: 'Deactivate account',
    text: 'They can no longer sign in. History stays.',
    label: 'Deactivate',
  },
  reactivate: {
    title: 'Reactivate account',
    text: 'They can sign in again.',
    label: 'Reactivate',
  },
  reset_password: {
    title: 'Reset password',
    text: 'A new temporary password, changed at the next sign-in.',
    label: 'Reset password',
  },
  unlock: {
    title: 'Unlock account',
    text: 'They can try to sign in again now.',
    label: 'Unlock',
  },
  delete: {
    title: 'Delete account',
    text: 'It has no data yet, so it goes for good.',
    label: 'Delete',
  },
}

function AccountView({ a }: { a: AccountDetail }) {
  const [confirm, setConfirm] = useState<Confirm | null>(null)
  const navigate = useNavigate()
  const [sent, setSent] = useState<{ password: string | null } | null>(null)
  const deactivate = useAccountMutation(accountsApi.deactivate)
  const reactivate = useAccountMutation(accountsApi.reactivate)
  const unlock = useAccountMutation(accountsApi.unlock)
  const reset = useAccountMutation(accountsApi.resetPassword)
  const remove = useAccountMutation(accountsApi.remove, { deletes: true })
  const mutations = { deactivate, reactivate, unlock, reset_password: reset, delete: remove }
  const can = (action: AccountAction) => a.allowedActions.includes(action)

  const run = () => {
    if (!confirm) return
    if (confirm === 'reset_password') {
      reset.mutate(
        { id: a.id },
        { onSuccess: (r) => (setConfirm(null), setSent({ password: r.temporaryPassword })) },
      )
    } else if (confirm === 'delete') {
      remove.mutate(
        { id: a.id },
        { onSuccess: () => void navigate(paths.accounts, { replace: true }) },
      )
    } else {
      mutations[confirm].mutate({ id: a.id }, { onSuccess: () => setConfirm(null) })
    }
  }
  const open = (action: Confirm) => {
    mutations[action].reset()
    setConfirm(action)
  }

  return (
    <div className="flex max-w-[860px] flex-col gap-5">
      <PageHeader
        above={
          <LinkButton variant="ghost" to={paths.accounts} className="-ml-3">
            Accounts
          </LinkButton>
        }
        title={a.fullName}
        description={
          <span className="flex flex-wrap items-center gap-1.5">
            <TreePill icon={ROLE_ICONS[a.role]} value={ROLE_LABELS[a.role]} label="Role" />
            <TreePill
              icon="clock"
              value={a.lastLoginAt ? formatRelative(a.lastLoginAt) : 'Never'}
              label="Last sign-in"
            />
            {a.isLocked && a.lockedUntil && (
              <TreePill icon="key" value={formatDateTime(a.lockedUntil)} label="Locked until" />
            )}
            {a.mustChangePassword && <Badge tone="warning">Temporary password</Badge>}
          </span>
        }
        actions={
          <>
            {can('unlock') && (
              <Button variant="secondary" onClick={() => open('unlock')}>
                <Icon name="key" /> Unlock
              </Button>
            )}
            {can('reset_password') && (
              <Button variant="secondary" onClick={() => open('reset_password')}>
                <Icon name="shield" /> Reset password
              </Button>
            )}
            {can('reactivate') && (
              <Button variant="secondary" onClick={() => open('reactivate')}>
                Reactivate
              </Button>
            )}
            {can('delete') && (
              <Button variant="danger" onClick={() => open('delete')}>
                Delete
              </Button>
            )}
            {can('deactivate') && (
              <Button variant="danger" onClick={() => open('deactivate')}>
                Deactivate
              </Button>
            )}
            {can('edit') && (
              <LinkButton variant="primary" to={accountEditPath(a.id)}>
                <Icon name="compose" /> Edit
              </LinkButton>
            )}
          </>
        }
      />

      <div className="grid gap-5 md:grid-cols-2">
        <Card>
          <CardHeader title="Account" aside={<AccountStatusBadge account={a} words />} />
          <dl className="flex flex-col gap-3 text-sm">
            {/* The e-mail signs in (out-of-scope item 24); the phone is contact information. */}
            <Row icon="send" label="E-mail">
              {a.email ?? <Dash />}
            </Row>
            <Row icon="chat" label="Phone">
              {a.phoneNumber ?? <Dash />}
            </Row>
            <Row icon="clock" label="Created">
              {formatDateTime(a.createdAt)}
            </Row>
          </dl>
        </Card>

        <Card>
          <div className="text-section mb-4 font-semibold">
            <RoleMark role={a.role} />
          </div>
          <RoleFacts a={a} />
        </Card>
      </div>

      {confirm && (
        <ConfirmDialog
          open
          onClose={() => setConfirm(null)}
          title={CONFIRMS[confirm].title}
          description={CONFIRMS[confirm].text}
          confirmLabel={CONFIRMS[confirm].label}
          onConfirm={run}
          loading={mutations[confirm].isPending}
          error={mutations[confirm].error?.message}
        />
      )}
      {sent && (
        <TemporaryPasswordDialog
          name={a.fullName}
          email={a.email}
          password={sent.password}
          onClose={() => setSent(null)}
        />
      )}
    </div>
  )
}

function RoleFacts({ a }: { a: AccountDetail }) {
  if (a.role === 'admin')
    return (
      <p className="text-muted flex items-center gap-2 text-sm">
        <Icon name="shield" /> No case content.
      </p>
    )
  if (a.role === 'customer')
    return (
      <p className="text-muted flex items-center gap-2 text-sm">
        <Icon name="building" /> Any building.
      </p>
    )
  if (a.role === 'technician') {
    return (
      <dl className="flex flex-col gap-3 text-sm">
        <Row icon="money" label="Hourly rate">
          {a.hourlyRate !== null ? (
            <span className="tabular-nums">{a.hourlyRate.toLocaleString('en-US')} VND</span>
          ) : (
            <Dash />
          )}
        </Row>
        <Row icon="wrench" label="Specialties">
          {a.specialties.length > 0 ? (
            <span className="flex flex-wrap justify-end gap-1">
              {a.specialties.map((s) => (
                <Badge key={s.id} tone="accent">
                  {s.name}
                </Badge>
              ))}
            </span>
          ) : (
            <Dash />
          )}
        </Row>
      </dl>
    )
  }
  if (a.buildings.length === 0) return <p className="text-muted text-sm">No building yet.</p>
  return (
    <ul className="flex flex-col text-sm">
      {a.buildings.map((b) => (
        <li
          key={b.buildingId}
          className="border-rule flex items-center justify-between gap-3 border-b py-2 first:pt-0 last:border-0"
        >
          <span className="flex items-center gap-2">
            <Icon name="building" className="text-muted" />
            {b.buildingName}
          </span>
          {a.role === 'staff' && (
            <Badge tone={b.isPrimary ? 'accent' : 'neutral'}>
              {b.isPrimary ? 'Primary' : 'Backup'}
            </Badge>
          )}
        </li>
      ))}
    </ul>
  )
}

function Row({ icon, label, children }: { icon?: IconName; label: string; children: ReactNode }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-muted flex items-center gap-2">
        {icon && <Icon name={icon} className="size-3.5" />}
        {label}
      </dt>
      <dd className="text-right">{children}</dd>
    </div>
  )
}

const Dash = () => <span className="text-muted">—</span>
