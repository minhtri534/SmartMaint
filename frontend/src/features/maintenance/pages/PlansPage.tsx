import { Link, useSearchParams } from 'react-router'
import { useKeptState } from '@/shared/utils/trail'
import { paths, planDetailPath } from '@/app/paths'
import { useAuth } from '@/features/auth'
import { TreePill, TreeTile } from '@/features/facilities'
import {
  EmptyBlock,
  ErrorBlock,
  LinkButton,
  LoadingBlock,
  PageHeader,
  SearchInput,
  SortHeader,
  sortRows,
  Tabs,
  useTableSort,
} from '@/shared/ui'
import { formatDate } from '@/shared/utils/format'
import { PlanStatusBadge } from '../components/PlanStatusBadge'
import { usePlans } from '../hooks'
import { everyListText, everyShort, type PlanStatus, type PlanSummary } from '../types'

/** Meeting note 18/11: an expired plan (every end day passed) has its own tab, apart from the archived ones. */
const TABS = [
  { value: 'running', label: 'Running', statuses: ['active'], expired: false },
  {
    value: 'waiting',
    label: 'Waiting',
    statuses: ['pending_approval'],
    expired: false,
  },
  {
    value: 'stopped',
    label: 'Stopped',
    statuses: ['paused', 'rejected'],
    expired: false,
  },
  { value: 'expired', label: 'Expired', statuses: ['active', 'paused'], expired: true },
  { value: 'archived', label: 'Archived', statuses: ['archived'], expired: false },
] as const satisfies readonly {
  value: string
  label: string
  statuses: readonly PlanStatus[]
  expired: boolean
}[]

/**
 * PM-01 Preventive maintenance plans of the caller's buildings, each with one or more triggers (like UpKeep). Staff make and run them; the Manager of the building
 * approves (E10). The list opens on what needs a look: the Manager on "Waiting". Council 21/12 (look E): an icon tile,
 * the name and icon + number pills, no line of text under the name.
 */
export function PlansPage() {
  const { user } = useAuth()
  const plans = usePlans()
  const [params, setParams] = useSearchParams()
  const fallback = user?.role === 'manager' ? 'waiting' : 'running'
  const tab =
    TABS.find((t) => t.value === params.get('tab')) ?? TABS.find((t) => t.value === fallback)!

  const inTab = (t: (typeof TABS)[number], p: PlanSummary) =>
    (t.statuses as readonly PlanStatus[]).includes(p.status) && p.expired === t.expired
  const [search, setSearch] = useKeptState('search', '')
  const { sort, toggle } = useTableSort<'name' | 'staff' | 'next'>()
  const words = search.trim().toLowerCase()
  const rows = sortRows(
    plans.data?.filter(
      (p) =>
        inTab(tab, p) &&
        (!words ||
          p.name.toLowerCase().includes(words) ||
          p.staff.fullName.toLowerCase().includes(words)),
    ) ?? [],
    sort,
    { name: (p) => p.name, staff: (p) => p.staff.fullName, next: (p) => p.nextDueDate },
  )

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Maintenance plans"
        actions={
          user?.role === 'staff' && (
            <LinkButton variant="primary" to={paths.planNew}>
              New plan
            </LinkButton>
          )
        }
      />
      <Tabs
        items={TABS.map((t) => ({
          value: t.value,
          label: t.label,
          count: plans.data?.filter((p) => inTab(t, p)).length,
        }))}
        value={tab.value}
        onChange={(v) => setParams({ tab: v }, { replace: true })}
      />
      <SearchInput
        label="Search plans"
        placeholder="Plan or staff"
        value={search}
        onChange={(e) => setSearch(e.target.value)}
      />
      {plans.isPending ? (
        <LoadingBlock rows={5} />
      ) : plans.error ? (
        <ErrorBlock
          what="the plans"
          message={plans.error.message}
          onRetry={() => void plans.refetch()}
        />
      ) : rows.length === 0 ? (
        <EmptyBlock>No plan here.</EmptyBlock>
      ) : (
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-border text-muted border-b text-xs">
              <SortHeader sortKey="name" sort={sort} onSort={toggle}>
                Plan
              </SortHeader>
              <th className="h-9 pr-4 font-normal">
                <span className="sr-only">Schedule and assets</span>
              </th>
              <SortHeader
                sortKey="staff"
                sort={sort}
                onSort={toggle}
                className="hidden md:table-cell"
              >
                Made by
              </SortHeader>
              <th className="h-9 pr-4 font-normal">Status</th>
              <SortHeader sortKey="next" sort={sort} onSort={toggle} align="right" className="pr-0">
                Next due
              </SortHeader>
            </tr>
          </thead>
          <tbody>
            {rows.map((p) => (
              <tr key={p.id} className="border-rule border-b align-top last:border-0">
                <td className="max-w-[420px] py-2 pr-4">
                  <Link
                    to={planDetailPath(p.id)}
                    className="group flex min-h-12 min-w-0 items-center gap-3"
                  >
                    <TreeTile icon="calendar" />
                    <span className="text-ink min-w-0 flex-1 truncate font-medium underline-offset-2 group-hover:underline">
                      {p.name}
                    </span>
                  </Link>
                </td>
                <td className="py-2 pr-4">
                  <span className="flex flex-wrap items-center gap-1.5">
                    <TreePill
                      icon="clock"
                      value={everyShort(p.every)}
                      label={everyListText(p.every)}
                    />
                    <TreePill icon="box" value={p.assetCount} label="Assets" />
                    {p.autoAddAssets && (
                      <TreePill icon="auto" value="On" label="Auto-add new assets" />
                    )}
                  </span>
                </td>
                <td
                  className="hidden py-2 pr-4 whitespace-nowrap md:table-cell"
                  title={
                    p.approvingManager
                      ? `${p.status === 'rejected' ? 'Rejected' : 'Approved'} by ${p.approvingManager.fullName}`
                      : undefined
                  }
                >
                  {p.staff.fullName}
                </td>
                <td className="py-2 pr-4">
                  <PlanStatusBadge status={p.status} expired={p.expired} />
                </td>
                <td className="py-2 text-right whitespace-nowrap tabular-nums">
                  {p.nextDueDate ? (
                    formatDate(p.nextDueDate)
                  ) : (
                    <span className="text-muted">—</span>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}
