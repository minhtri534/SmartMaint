import { Link } from 'react-router'
import { useKeptState } from '@/shared/utils/trail'
import { accountDetailPath, paths } from '@/app/paths'
import { TreePill } from '@/features/facilities'
import { ROLE_LABELS, ROLES, type Role } from '@/shared/types/role'
import {
  Button,
  EmptyBlock,
  ErrorBlock,
  FilterSelect,
  Icon,
  LinkButton,
  LoadingBlock,
  PageHeader,
  SearchInput,
} from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { formatRelative } from '@/shared/utils/format'
import { AccountStatusBadge, RoleMark } from '../components/AccountBadges'
import { ROLE_ICONS } from '../role-icon'
import { useAccounts } from '../hooks'
import { STATUS_LABELS, type AccountListFilters, type AccountStatus } from '../types'

/** ADM-02 User list. Question: "Who has an account, in which role, and can they sign in?" */
export function AccountListPage() {
  const [filters, setFilters] = useKeptState<AccountListFilters>('filters', { page: 1 })
  const accounts = useAccounts(filters)
  const set = (patch: Partial<AccountListFilters>) =>
    setFilters((f) => ({ ...f, ...patch, page: 1 }))

  const data = accounts.data
  const lastPage = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1
  const locked = data?.items.filter((a) => a.isLocked).length ?? 0

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Accounts"
        description={
          data && (
            <span className="flex flex-wrap items-center gap-1.5">
              <TreePill icon="users" value={data.totalCount} label="Accounts" />
              {locked > 0 && <TreePill icon="key" value={locked} label="Locked, this page" />}
            </span>
          )
        }
        actions={
          <LinkButton to={paths.accountNew} variant="primary">
            <Icon name="plus" /> New account
          </LinkButton>
        }
      />

      {/* One 32px filter row, like Cases (16/11): search, then the narrowing filters. */}
      <div className="flex flex-wrap items-center gap-2">
        <SearchInput
          label="Search accounts"
          placeholder="Search"
          value={filters.search ?? ''}
          onChange={(e) => set({ search: e.target.value || undefined })}
        />
        <FilterSelect
          label="Role"
          value={filters.role ?? ''}
          onChange={(e) => set({ role: (e.target.value || undefined) as Role | undefined })}
        >
          <option value="">All</option>
          {ROLES.map((r) => (
            <option key={r} value={r}>
              {ROLE_LABELS[r]}
            </option>
          ))}
        </FilterSelect>
        <FilterSelect
          label="Status"
          value={filters.status ?? ''}
          onChange={(e) =>
            set({ status: (e.target.value || undefined) as AccountStatus | undefined })
          }
        >
          <option value="">Any</option>
          {(['active', 'deactivated'] as const).map((s) => (
            <option key={s} value={s}>
              {STATUS_LABELS[s]}
            </option>
          ))}
        </FilterSelect>
      </div>

      {accounts.isPending ? (
        <LoadingBlock rows={6} />
      ) : accounts.error ? (
        <ErrorBlock
          what="the accounts"
          message={accounts.error.message}
          onRetry={() => void accounts.refetch()}
        />
      ) : data!.items.length === 0 ? (
        <EmptyBlock>No account.</EmptyBlock>
      ) : (
        <>
          <table className="hidden w-full text-left text-sm md:table">
            <thead>
              <tr className="border-border text-muted border-b text-xs">
                <th className="h-9 pr-4 font-normal">Name</th>
                <th className="h-9 pr-4 font-normal">Role</th>
                <th className="h-9 pr-4 font-normal">Status</th>
                <th
                  className="h-9 text-right font-normal"
                  aria-sort={
                    filters.lastSignIn === 'asc'
                      ? 'ascending'
                      : filters.lastSignIn === 'desc'
                        ? 'descending'
                        : 'none'
                  }
                >
                  <button
                    type="button"
                    onClick={() =>
                      set({ lastSignIn: filters.lastSignIn === 'desc' ? 'asc' : 'desc' })
                    }
                    className="hover:text-ink inline-flex items-center gap-1 transition-colors duration-150"
                  >
                    Last sign-in
                    <Icon
                      name="back"
                      className={cn(
                        'size-3.5 transition-transform duration-150',
                        filters.lastSignIn === 'asc' ? 'rotate-90' : '-rotate-90',
                        !filters.lastSignIn && 'opacity-40',
                      )}
                    />
                  </button>
                </th>
              </tr>
            </thead>
            <tbody>
              {data!.items.map((a) => (
                <tr key={a.id} className="border-rule border-b last:border-0">
                  <td className="py-2.5 pr-4">
                    <Link
                      to={accountDetailPath(a.id)}
                      className="text-ink font-medium underline-offset-2 hover:underline"
                    >
                      {a.fullName}
                    </Link>
                    {/* the e-mail signs in */}
                    <div className="text-muted mt-0.5 truncate text-[13px]">{a.email ?? '—'}</div>
                  </td>
                  <td className="py-2.5 pr-4">
                    <RoleMark role={a.role} />
                  </td>
                  <td className="py-2.5 pr-4">
                    <AccountStatusBadge account={a} />
                  </td>
                  <td className="text-muted py-2.5 text-right tabular-nums">
                    {a.lastLoginAt ? formatRelative(a.lastLoginAt) : '—'}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>

          <ul className="flex flex-col md:hidden">
            {data!.items.map((a) => (
              <li key={a.id} className="border-rule border-b py-2.5 last:border-0">
                <Link to={accountDetailPath(a.id)} className="flex items-center gap-3">
                  <Icon name={ROLE_ICONS[a.role]} className="text-muted size-5" />
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-medium">{a.fullName}</span>
                    <span className="text-muted block truncate text-[13px]">{a.email ?? '—'}</span>
                  </span>
                  <AccountStatusBadge account={a} />
                </Link>
              </li>
            ))}
          </ul>

          {lastPage > 1 && (
            <div className="flex items-center justify-end gap-1 text-sm">
              <Button
                variant="ghost"
                aria-label="Previous page"
                title="Previous page"
                className="w-8 px-0"
                disabled={filters.page <= 1}
                onClick={() => setFilters((f) => ({ ...f, page: f.page - 1 }))}
              >
                <Icon name="back" />
              </Button>
              <span className="text-muted tabular-nums">
                {filters.page} / {lastPage}
              </span>
              <Button
                variant="ghost"
                aria-label="Next page"
                title="Next page"
                className="w-8 px-0"
                disabled={filters.page >= lastPage}
                onClick={() => setFilters((f) => ({ ...f, page: f.page + 1 }))}
              >
                <Icon name="chevron" />
              </Button>
            </div>
          )}
        </>
      )}
    </div>
  )
}
