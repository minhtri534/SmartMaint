import { Link } from 'react-router'
import { paths } from '@/app/paths'
import { TreePill } from '@/features/facilities'
import {
  Card,
  CardHeader,
  EmptyBlock,
  ErrorBlock,
  Icon,
  type IconName,
  LinkButton,
  LoadingBlock,
  PageHeader,
} from '@/shared/ui'
import { formatRelative } from '@/shared/utils/format'
import { RoleMark } from '../components/AccountBadges'
import { useAdminOverview } from '../hooks'

const OPERATION_WORDS: Record<string, string> = {
  sign_in: 'signed in',
  create: 'created',
  update: 'updated',
  deactivate: 'deactivated',
  reactivate: 'reactivated',
  reset_password: 'reset the password of',
  unlock: 'unlocked',
  delete: 'deleted',
  retire: 'retired',
  // 01/12: every role is audited; a workflow step (approve, accept, complete...)
  action: 'worked on',
}
const OPERATION_ICONS: Record<string, IconName> = {
  sign_in: 'key',
  create: 'plus',
  update: 'compose',
  deactivate: 'close',
  reactivate: 'back',
  reset_password: 'shield',
  unlock: 'key',
  delete: 'close',
  retire: 'close',
  action: 'wrench',
}
const TARGET_WORDS: Record<string, string> = {
  account: 'an account',
  priority_level: 'an SLA level',
  case: 'a case',
  maintenance_plan: 'a maintenance plan',
  asset_change_list: 'a setup request',
  checklist: 'a checklist',
  building: 'a building',
  floor: 'a floor',
  room: 'a room',
  asset: 'an asset',
}

/** ADM-01 Administrator home. Question: "Can everyone sign in, and what changed lately?" No case content (BR-11). */
export function AdminHomePage() {
  const overview = useAdminOverview()

  if (overview.isPending) return <LoadingBlock rows={4} />
  if (overview.error)
    return (
      <ErrorBlock
        what="the overview"
        message={overview.error.message}
        onRetry={() => void overview.refetch()}
      />
    )

  const o = overview.data
  const active = o.accounts.reduce((n, r) => n + r.active, 0)
  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Administration"
        description={
          <span className="flex flex-wrap items-center gap-1.5">
            <TreePill icon="users" value={active} label="Active accounts" />
            <TreePill icon="key" value={o.lockedNow} label="Locked after wrong passwords" />
            {o.mustChangePassword > 0 && (
              <TreePill
                icon="shield"
                value={o.mustChangePassword}
                label="Still on a temporary password"
              />
            )}
          </span>
        }
        actions={
          <LinkButton variant="primary" to={paths.accountNew}>
            <Icon name="plus" /> New account
          </LinkButton>
        }
      />

      <div className="grid gap-5 lg:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]">
        <Card>
          <CardHeader
            title="Accounts by role"
            aside={
              <Link to={paths.accounts} className="text-sm underline-offset-2 hover:underline">
                All accounts
              </Link>
            }
          />
          <table className="w-full text-sm">
            <thead>
              <tr className="border-border text-muted border-b text-xs">
                <th className="h-8 text-left font-normal">Role</th>
                <th className="h-8 text-right font-normal">Active</th>
                <th className="h-8 text-right font-normal">Deactivated</th>
              </tr>
            </thead>
            <tbody>
              {o.accounts.map((r) => (
                <tr key={r.role} className="border-rule border-b last:border-0">
                  <td className="py-2">
                    <RoleMark role={r.role} />
                  </td>
                  <td className="py-2 text-right tabular-nums">{r.active}</td>
                  <td className="text-muted py-2 text-right tabular-nums">
                    {r.deactivated || '—'}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>

        <Card>
          <CardHeader
            title="Recent activity"
            aside={
              <Link to={paths.auditLog} className="text-sm underline-offset-2 hover:underline">
                Audit log
              </Link>
            }
          />
          {o.recentActivity.length === 0 ? (
            <EmptyBlock>Nothing recorded yet.</EmptyBlock>
          ) : (
            <ul className="flex flex-col text-sm">
              {o.recentActivity.map((a) => (
                <li
                  key={a.id}
                  className="border-rule flex justify-between gap-3 border-b py-2 first:pt-0 last:border-0"
                >
                  <span className="flex min-w-0 items-center gap-2">
                    <Icon name={OPERATION_ICONS[a.operation] ?? 'log'} className="text-muted" />
                    <span className="min-w-0 truncate">
                      {a.actorName} {OPERATION_WORDS[a.operation] ?? a.operation}
                      {a.operation !== 'sign_in' && (
                        <> {TARGET_WORDS[a.targetType] ?? a.targetType}</>
                      )}
                    </span>
                  </span>
                  <span className="text-muted flex-none tabular-nums">
                    {formatRelative(a.occurredAt)}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </div>
    </div>
  )
}
