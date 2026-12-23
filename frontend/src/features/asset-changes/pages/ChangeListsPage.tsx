import { Link, useSearchParams } from 'react-router'
import { useKeptState } from '@/shared/utils/trail'
import { assetChangeDetailPath, paths } from '@/app/paths'
import { useAuth } from '@/features/auth'
import { TreePill } from '@/features/facilities'
import {
  EmptyBlock,
  ErrorBlock,
  Icon,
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
import { ChangeListStatusBadge } from '../components/ChangeListStatusBadge'
import { useChangeLists } from '../hooks'
import type { ChangeListStatus } from '../types'

const TABS = [
  { value: 'draft', label: 'Drafts', roles: ['staff'] },
  { value: 'pending', label: 'Waiting', roles: ['staff', 'manager'] },
  { value: 'rejected', label: 'Rejected', roles: ['staff', 'manager'] },
  { value: 'approved', label: 'Approved', roles: ['staff', 'manager'] },
] as const satisfies readonly { value: ChangeListStatus; label: string; roles: readonly string[] }[]

/**
 * Asset changes (meeting note 18/11): the lists of changes to floors, rooms and assets. The staff write them (their
 * drafts are theirs alone, until they lose the building) and send them; a manager of the building approves or rejects. Opens on what needs a look:
 * the staff on their drafts, the manager on the lists waiting.
 */
export function ChangeListsPage() {
  const { user } = useAuth()
  const lists = useChangeLists()
  const [params, setParams] = useSearchParams()
  const isStaff = user?.role === 'staff'
  const tabs = TABS.filter((t) => (t.roles as readonly string[]).includes(user?.role ?? ''))
  const tab = tabs.find((t) => t.value === params.get('tab')) ?? tabs[0]!
  const [search, setSearch] = useKeptState('search', '')
  const { sort, toggle } = useTableSort<'title' | 'building' | 'updated'>({
    key: 'updated',
    dir: 'desc',
  })
  const words = search.trim().toLowerCase()
  const rows = sortRows(
    (lists.data ?? []).filter(
      (l) =>
        l.status === tab.value &&
        (!words ||
          l.title.toLowerCase().includes(words) ||
          l.code.toLowerCase().includes(words) ||
          l.staff.fullName.toLowerCase().includes(words)),
    ),
    sort,
    {
      title: (l) => l.title,
      building: (l) => l.buildingNames.join(', '),
      updated: (l) => l.updatedAt,
    },
  )
  const waiting = lists.data?.filter((l) => l.status === 'pending').length ?? 0

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Setup requests"
        description={
          lists.data && (
            <TreePill
              icon="clock"
              value={waiting}
              label={isStaff ? 'Waiting for a manager' : 'Waiting for your approval'}
            />
          )
        }
        actions={
          isStaff && (
            <LinkButton variant="primary" to={paths.assetChangeDraft}>
              <Icon name="plus" /> New setup request
            </LinkButton>
          )
        }
      />
      <Tabs
        items={tabs.map((t) => ({
          value: t.value,
          label: t.label,
          count: lists.data?.filter((l) => l.status === t.value).length,
        }))}
        value={tab.value}
        onChange={(v) => setParams({ tab: v }, { replace: true })}
      />
      <SearchInput
        label="Search setup requests"
        placeholder="Search"
        value={search}
        onChange={(e) => setSearch(e.target.value)}
      />
      {lists.isPending ? (
        <LoadingBlock rows={4} />
      ) : lists.error ? (
        <ErrorBlock
          what="the setup requests"
          message={lists.error.message}
          onRetry={() => void lists.refetch()}
        />
      ) : rows.length === 0 ? (
        <EmptyBlock>Nothing here.</EmptyBlock>
      ) : (
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-border text-muted border-b text-xs">
              <SortHeader sortKey="title" sort={sort} onSort={toggle}>
                List
              </SortHeader>
              <SortHeader
                sortKey="building"
                sort={sort}
                onSort={toggle}
                className="hidden md:table-cell"
              >
                Building
              </SortHeader>
              <th className="h-9 pr-4 font-normal">Status</th>
              <SortHeader
                sortKey="updated"
                sort={sort}
                onSort={toggle}
                align="right"
                className="pr-0"
              >
                Updated
              </SortHeader>
            </tr>
          </thead>
          <tbody>
            {rows.map((l) => (
              <tr key={l.id} className="border-rule border-b last:border-0">
                <td className="max-w-[420px] py-2.5 pr-4">
                  <Link
                    to={assetChangeDetailPath(l.id)}
                    className="text-ink block truncate font-medium underline-offset-2 hover:underline"
                  >
                    {l.title}
                  </Link>
                  <div className="mt-1 flex flex-wrap items-center gap-1.5">
                    <span className="text-muted font-mono text-xs">{l.code}</span>
                    <TreePill icon="swap" value={l.itemCount} label="Changes" />
                    <TreePill icon="users" value={l.staff.fullName} label="Staff" />
                  </div>
                </td>
                <td className="hidden py-2.5 pr-4 md:table-cell">
                  <span className="flex items-center gap-1.5" title={l.buildingNames.join(', ')}>
                    <Icon name="building" className="text-muted" />
                    {l.buildingNames[0] ?? '—'}
                    {l.buildingNames.length > 1 && (
                      <span className="text-muted text-xs">+{l.buildingNames.length - 1}</span>
                    )}
                  </span>
                </td>
                <td className="py-2.5 pr-4">
                  <ChangeListStatusBadge status={l.status} />
                </td>
                <td className="text-muted py-2.5 text-right whitespace-nowrap tabular-nums">
                  {formatDate(l.updatedAt)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}
