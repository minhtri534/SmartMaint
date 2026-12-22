import { Link } from 'react-router'
import { paths } from '@/app/paths'
import { ROLE_LABELS } from '@/shared/types/role'
import {
  Card,
  EmptyBlock,
  ErrorBlock,
  Icon,
  type IconName,
  KpiCard,
  LinkButton,
  LoadingBlock,
  PageHeader,
  PanelHeader,
  Rise,
} from '@/shared/ui'
import { formatRelative } from '@/shared/utils/format'
import { useAdminOverview } from '../hooks'
import { ROLE_ICONS } from '../role-icon'

const OPERATION_WORDS: Record<string, string> = {
  sign_in: 'signed in',
  sign_in_failed: 'failed to sign in',
  account_locked: 'was locked out',
  change_password: 'changed their password',
  create: 'created',
  update: 'updated',
  deactivate: 'deactivated',
  reactivate: 'reactivated',
  reset_password: 'reset a password',
  unlock: 'unlocked',
  delete: 'deleted',
  retire: 'retired',
  // 01/12: every role is audited; a workflow step (approve, accept, complete...)
  action: 'worked on',
}
/** About the actor's own account: no "an account" after the words, and a key as icon. */
const OWN_ACCOUNT = ['sign_in', 'sign_in_failed', 'account_locked', 'change_password']
const TARGET_WORDS: Record<string, string> = {
  account: 'an account',
  priority_level: 'an SLA level',
  case: 'a case',
  maintenance_plan: 'a plan',
  asset_change_list: 'a setup request',
  checklist: 'a checklist',
  building: 'a building',
  floor: 'a floor',
  room: 'a room',
  asset: 'an asset',
}
/** Council 21/12 (comment 9, look E): the thing touched is an icon tile, not a word. */
const TARGET_ICONS: Record<string, IconName> = {
  account: 'users',
  priority_level: 'clock',
  case: 'requests',
  maintenance_plan: 'calendar',
  asset_change_list: 'swap',
  checklist: 'checklist',
  building: 'building',
  floor: 'layers',
  room: 'door',
  asset: 'box',
}

/** How many recent actions the card shows; the audit log has the rest. */
const RECENT = 8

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
  const deactivated = o.accounts.reduce((n, r) => n + r.deactivated, 0)

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Administration"
        actions={
          <LinkButton variant="primary" to={paths.accountNew}>
            <Icon name="plus" className="size-4" />
            New account
          </LinkButton>
        }
      />

      <div className="grid grid-cols-2 gap-3 sm:gap-5 xl:grid-cols-4">
        <KpiCard
          index={0}
          label="Active"
          value={active}
          icon="users"
          hue="blue"
          to={paths.accounts}
        />
        <KpiCard
          index={1}
          label="Locked"
          value={o.lockedNow}
          icon="key"
          hue="red"
          alert={o.lockedNow > 0}
          to={paths.accounts}
        />
        <KpiCard
          index={2}
          label="Temp. password"
          value={o.mustChangePassword}
          icon="shield"
          hue="orange"
          to={paths.accounts}
        />
        <KpiCard
          index={3}
          label="Deactivated"
          value={deactivated}
          icon="close"
          hue="violet"
          to={paths.accounts}
        />
      </div>

      <div className="grid items-start gap-5 lg:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]">
        <Rise index={4}>
          <Card>
            <PanelHeader
              title="Accounts by role"
              aside={<ArrowLink to={paths.accounts} label="All accounts" />}
            />
            <ul className="flex flex-col">
              {o.accounts.map((r) => (
                <li
                  key={r.role}
                  className="border-rule flex min-h-14 items-center gap-3 border-b py-2 last:border-0"
                >
                  <span className="bg-accent-soft text-accent-ink grid size-10 flex-none place-items-center rounded-xl">
                    <Icon name={ROLE_ICONS[r.role]} className="size-5" />
                  </span>
                  <span className="min-w-0 flex-1 truncate font-medium">{ROLE_LABELS[r.role]}</span>
                  <Pill icon="checkCircle" value={r.active} label="Active" />
                  {r.deactivated > 0 && (
                    <Pill icon="close" value={r.deactivated} label="Deactivated" />
                  )}
                </li>
              ))}
            </ul>
          </Card>
        </Rise>

        <Rise index={5}>
          <Card>
            <PanelHeader
              title="Recent activity"
              aside={<ArrowLink to={paths.auditLog} label="Audit log" />}
            />
            {o.recentActivity.length === 0 ? (
              <EmptyBlock>Nothing recorded yet.</EmptyBlock>
            ) : (
              <ul className="flex flex-col text-sm">
                {o.recentActivity.slice(0, RECENT).map((a) => (
                  <li
                    key={a.id}
                    className="border-rule flex min-h-12 items-center gap-3 border-b py-2 last:border-0"
                  >
                    <span
                      title={TARGET_WORDS[a.targetType] ?? a.targetType}
                      className="bg-active text-muted grid size-8 flex-none place-items-center rounded-lg"
                    >
                      <Icon
                        name={
                          OWN_ACCOUNT.includes(a.operation)
                            ? 'key'
                            : (TARGET_ICONS[a.targetType] ?? 'log')
                        }
                        className="size-4"
                      />
                    </span>
                    <span className="min-w-0 flex-1 truncate">
                      <span className="font-medium">{a.actorName}</span>{' '}
                      <span className="text-muted">
                        {OPERATION_WORDS[a.operation] ?? a.operation}
                        {!OWN_ACCOUNT.includes(a.operation) &&
                          a.operation !== 'reset_password' &&
                          ` ${TARGET_WORDS[a.targetType] ?? a.targetType}`}
                      </span>
                    </span>
                    <span className="text-faint flex-none text-xs tabular-nums">
                      {formatRelative(a.occurredAt)}
                    </span>
                  </li>
                ))}
              </ul>
            )}
            {o.recentActivity.length > RECENT && (
              <Link
                to={paths.auditLog}
                className="text-accent-ink mt-2 flex min-h-10 items-center gap-1 text-sm font-semibold underline-offset-2 hover:underline"
              >
                +{o.recentActivity.length - RECENT} more
                <Icon name="arrowRight" className="size-3.5" />
              </Link>
            )}
          </Card>
        </Rise>
      </div>
    </div>
  )
}

function Pill({ icon, value, label }: { icon: IconName; value: number; label: string }) {
  return (
    <span
      title={label}
      className="bg-active text-pill-neutral-ink flex h-6 flex-none items-center gap-1 rounded-full px-2 text-xs font-semibold tabular-nums"
    >
      <Icon name={icon} className="text-muted size-3.5" />
      {value}
      <span className="sr-only">{label}</span>
    </span>
  )
}

function ArrowLink({ to, label }: { to: string; label: string }) {
  return (
    <Link
      to={to}
      aria-label={label}
      title={label}
      className="bump text-muted hover:text-ink grid size-8 flex-none place-items-center rounded-full transition-colors duration-150"
    >
      <Icon name="arrowRight" className="size-4" />
    </Link>
  )
}
