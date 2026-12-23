import { useKeptState } from '@/shared/utils/trail'
import { ROLE_ICONS } from '@/features/accounts'
import { TreePill } from '@/features/facilities'
import {
  Button,
  controlClass,
  EmptyBlock,
  ErrorBlock,
  FilterSelect,
  Icon,
  LoadingBlock,
  PageHeader,
} from '@/shared/ui'
import { ROLE_LABELS, ROLES, type Role } from '@/shared/types/role'
import { formatDateTime } from '@/shared/utils/format'
import { useAuditLog } from '../hooks'
import {
  AUDIT_OPERATIONS,
  AUDIT_TARGETS,
  OPERATION_LABELS,
  TARGET_LABELS,
  type AuditFilters,
  type AuditOperation,
  type AuditRow,
  type AuditTarget,
} from '../types'

/**
 * ADM-08 Audit log: append-only, newest first. Since 01/12 it records the actions of every role (sign-ins, case steps,
 * change lists, plans, checklists, account and catalog changes), filtered by role. Each row opens to show the old and
 * new values.
 */
export function AuditLogPage() {
  const [filters, setFilters] = useKeptState<AuditFilters>('filters', { page: 1 })
  const rows = useAuditLog(filters)
  const set = (patch: Partial<AuditFilters>) => setFilters((f) => ({ ...f, ...patch, page: 1 }))
  const data = rows.data
  const lastPage = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Audit log"
        description={data && <TreePill icon="log" value={data.totalCount} label="Actions" />}
      />

      {/* One 32px filter row (16/11): who, what, which action, then the day range. */}
      <div className="flex flex-wrap items-center gap-2 text-sm">
        <FilterSelect
          label="Role"
          value={filters.role ?? ''}
          onChange={(e) => set({ role: (e.target.value || undefined) as Role | undefined })}
        >
          <option value="">Any</option>
          {ROLES.map((r) => (
            <option key={r} value={r}>
              {ROLE_LABELS[r]}
            </option>
          ))}
        </FilterSelect>
        <FilterSelect
          label="Record"
          value={filters.targetType ?? ''}
          onChange={(e) =>
            set({ targetType: (e.target.value || undefined) as AuditTarget | undefined })
          }
        >
          <option value="">Any</option>
          {AUDIT_TARGETS.map((t) => (
            <option key={t} value={t}>
              {TARGET_LABELS[t]}
            </option>
          ))}
        </FilterSelect>
        <FilterSelect
          label="Action"
          value={filters.operation ?? ''}
          onChange={(e) =>
            set({ operation: (e.target.value || undefined) as AuditOperation | undefined })
          }
        >
          <option value="">Any</option>
          {AUDIT_OPERATIONS.map((o) => (
            <option key={o} value={o}>
              {OPERATION_LABELS[o]}
            </option>
          ))}
        </FilterSelect>
        <Icon name="calendar" className="text-muted ml-1" />
        <input
          type="date"
          aria-label="From"
          value={filters.from ?? ''}
          onChange={(e) => set({ from: e.target.value || undefined })}
          className={controlClass() + ' h-8 max-w-36'}
        />
        <span className="text-muted">–</span>
        <input
          type="date"
          aria-label="To"
          value={filters.to ?? ''}
          onChange={(e) => set({ to: e.target.value || undefined })}
          className={controlClass() + ' h-8 max-w-36'}
        />
        <FilterSelect
          label="Sort"
          neutral
          className="sm:ml-auto"
          value={filters.oldestFirst ? 'oldest' : 'newest'}
          onChange={(e) => set({ oldestFirst: e.target.value === 'oldest' || undefined })}
        >
          <option value="newest">Newest first</option>
          <option value="oldest">Oldest first</option>
        </FilterSelect>
      </div>

      {rows.isPending ? (
        <LoadingBlock rows={8} />
      ) : rows.error ? (
        <ErrorBlock
          what="the audit log"
          message={rows.error.message}
          onRetry={() => void rows.refetch()}
        />
      ) : data!.items.length === 0 ? (
        <EmptyBlock>No action.</EmptyBlock>
      ) : (
        <>
          <ul className="flex flex-col">
            {data!.items.map((r) => (
              <AuditItem key={r.id} row={r} />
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

/** The record changed, read from the JSON (the ERD has no TargetID column). */
function subject(row: AuditRow) {
  const value = JSON.parse(row.newValue ?? row.oldValue ?? '{}') as Record<string, unknown>
  if (row.targetType === 'account')
    return String(value.email ?? value.username ?? value.fullName ?? '')
  // A workflow step: the case / list code and the step taken, e.g. "CS-000123 approve".
  const step = value.action ? ` ${String(value.action).toLowerCase()}` : ''
  return String(value.code ?? value.name ?? value.roomNumber ?? value.floorNumber ?? '') + step
}

function AuditItem({ row }: { row: AuditRow }) {
  return (
    <li className="border-rule border-b py-2.5 last:border-0">
      <details className="group">
        <summary className="flex cursor-pointer list-none items-center justify-between gap-3 text-sm">
          <span className="flex min-w-0 items-center gap-2">
            {/* a value the page does not know yet prints as sent instead of crashing the page */}
            <Icon
              name="chevron"
              className="text-muted size-3.5 transition-transform group-open:rotate-90"
            />
            <span title={ROLE_LABELS[row.actorRole] ?? row.actorRole} className="flex">
              <Icon name={ROLE_ICONS[row.actorRole] ?? 'users'} className="text-muted" />
              <span className="sr-only">{ROLE_LABELS[row.actorRole] ?? row.actorRole}</span>
            </span>
            <span className="min-w-0">
              <span className="font-medium">{row.actorName}</span> ·{' '}
              {OPERATION_LABELS[row.operation] ?? row.operation}{' '}
              {(TARGET_LABELS[row.targetType] ?? row.targetType).toLowerCase()}{' '}
              <span className="font-mono text-xs">{subject(row)}</span>
            </span>
          </span>
          <span className="text-muted flex-none tabular-nums">
            {formatDateTime(row.occurredAt)}
          </span>
        </summary>
        <div className="mt-3 grid gap-3 md:grid-cols-2">
          <JsonBox label="Before" value={row.oldValue} />
          <JsonBox label="After" value={row.newValue} />
        </div>
      </details>
    </li>
  )
}

function JsonBox({ label, value }: { label: string; value: string | null }) {
  return (
    <div>
      <div className="text-muted mb-1 text-xs">{label}</div>
      <pre className="bg-raised rounded-lg p-3 font-mono text-xs whitespace-pre-wrap">
        {value ? JSON.stringify(JSON.parse(value), null, 2) : '—'}
      </pre>
    </div>
  )
}
