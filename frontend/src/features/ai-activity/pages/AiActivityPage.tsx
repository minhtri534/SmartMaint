import { useKeptState } from '@/shared/utils/trail'
import { StatStrip } from '@/features/analytics'
import {
  Badge,
  Button,
  controlClass,
  EmptyBlock,
  ErrorBlock,
  FilterSelect,
  LoadingBlock,
  PageHeader,
} from '@/shared/ui'
import { ROLE_LABELS, type Role } from '@/shared/types/role'
import { formatDateTime } from '@/shared/utils/format'
import { useAiActivity, useAiActivitySummary } from '../hooks'
import {
  AI_FEATURES,
  AI_ROLES,
  FEATURE_LABELS,
  type AiActivityFilters,
  type AiActivitySummary,
  type AiFeature,
} from '../types'

/**
 * AI activity (Administrator). Leader 29/09 + team rules: every question asked to the AI is recorded, and the
 * Administrator sees only its metadata — who asked, when, with which role and feature, and whether the AI answered.
 * The question and the answer are never sent to this page.
 */
export function AiActivityPage() {
  const [filters, setFilters] = useKeptState<AiActivityFilters>('filters', { page: 1 })
  const rows = useAiActivity(filters)
  const summary = useAiActivitySummary(filters)
  const set = (patch: Partial<AiActivityFilters>) =>
    setFilters((f) => ({ ...f, ...patch, page: 1 }))
  const data = rows.data
  const lastPage = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1

  return (
    <div className="flex flex-col gap-5">
      <PageHeader title="AI activity" description={summary.data && finding(summary.data)} />

      {summary.data && summary.data.total > 0 && (
        <StatStrip
          className="md:grid-cols-4"
          items={[
            { label: 'Questions', value: summary.data.total, hint: 'match the filters' },
            {
              label: 'Without an answer',
              value: summary.data.unanswered,
              hint: 'AI off, busy or timed out',
              tone: summary.data.unanswered > 0 ? 'alert' : undefined,
            },
            ...AI_FEATURES.slice(0, 2).map((f) => ({
              label: FEATURE_LABELS[f],
              value: summary.data!.byFeature[f] ?? 0,
            })),
          ]}
        />
      )}

      {/* One 32px filter row, like the audit log. */}
      <div className="flex flex-wrap items-center gap-2 text-sm">
        <FilterSelect
          label="Role"
          value={filters.role ?? ''}
          onChange={(e) => set({ role: (e.target.value || undefined) as Role | undefined })}
        >
          <option value="">Any</option>
          {AI_ROLES.map((r) => (
            <option key={r} value={r}>
              {ROLE_LABELS[r]}
            </option>
          ))}
        </FilterSelect>
        <FilterSelect
          label="Feature"
          value={filters.feature ?? ''}
          onChange={(e) => set({ feature: (e.target.value || undefined) as AiFeature | undefined })}
        >
          <option value="">Any</option>
          {AI_FEATURES.map((f) => (
            <option key={f} value={f}>
              {FEATURE_LABELS[f]}
            </option>
          ))}
        </FilterSelect>
        <FilterSelect
          label="Answer"
          value={filters.answered === undefined ? '' : String(filters.answered)}
          onChange={(e) =>
            set({ answered: e.target.value === '' ? undefined : e.target.value === 'true' })
          }
        >
          <option value="">Any</option>
          <option value="true">Answered</option>
          <option value="false">No answer</option>
        </FilterSelect>
        <span className="text-muted ml-1">From</span>
        <input
          type="date"
          aria-label="From"
          value={filters.from ?? ''}
          onChange={(e) => set({ from: e.target.value || undefined })}
          className={controlClass() + ' h-8 max-w-36'}
        />
        <span className="text-muted">to</span>
        <input
          type="date"
          aria-label="To"
          value={filters.to ?? ''}
          onChange={(e) => set({ to: e.target.value || undefined })}
          className={controlClass() + ' h-8 max-w-36'}
        />
      </div>

      {rows.isPending ? (
        <LoadingBlock rows={8} />
      ) : rows.error ? (
        <ErrorBlock
          what="the AI activity"
          message={rows.error.message}
          onRetry={() => void rows.refetch()}
        />
      ) : data!.items.length === 0 ? (
        <EmptyBlock>No question to the AI matches these filters.</EmptyBlock>
      ) : (
        <>
          <table className="w-full text-sm">
            <thead>
              <tr className="text-muted text-left text-xs">
                <th className="pb-2 font-normal">who asked</th>
                <th className="pb-2 font-normal max-md:hidden">feature</th>
                <th className="pb-2 font-normal">answer</th>
                <th className="pb-2 text-right font-normal">when</th>
              </tr>
            </thead>
            <tbody>
              {data!.items.map((r) => (
                <tr key={r.id} className="border-rule border-t">
                  <td className="py-3 pr-3">
                    <div className="font-medium">{r.userName}</div>
                    <div className="text-muted text-[13px]">
                      {/* a value the page does not know yet prints as sent instead of crashing */}
                      {ROLE_LABELS[r.role] ?? r.role}
                      <span className="md:hidden">
                        {' · '}
                        {FEATURE_LABELS[r.feature] ?? r.feature}
                      </span>
                    </div>
                  </td>
                  <td className="py-3 pr-3 max-md:hidden">
                    {FEATURE_LABELS[r.feature] ?? r.feature}
                  </td>
                  <td className="py-3 pr-3">
                    {r.answered ? (
                      <Badge tone="positive">Answered</Badge>
                    ) : (
                      <Badge tone="warning">No answer</Badge>
                    )}
                  </td>
                  <td className="text-muted py-3 text-right tabular-nums">
                    {formatDateTime(r.sentAt)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          {lastPage > 1 && (
            <div className="flex items-center justify-end gap-2 text-sm">
              <span className="text-muted tabular-nums">
                Page {filters.page} of {lastPage}
              </span>
              <Button
                variant="ghost"
                disabled={filters.page <= 1}
                onClick={() => setFilters((f) => ({ ...f, page: f.page - 1 }))}
              >
                Previous
              </Button>
              <Button
                variant="ghost"
                disabled={filters.page >= lastPage}
                onClick={() => setFilters((f) => ({ ...f, page: f.page + 1 }))}
              >
                Next
              </Button>
            </div>
          )}
        </>
      )}

      <p className="text-muted text-[13px]">
        Questions and answers stay private: this page only shows who asked, when, and whether the AI
        answered.
      </p>
    </div>
  )
}

/** The line under the title: what the data says (rule U5). */
function finding(s: AiActivitySummary) {
  if (s.total === 0) return 'Nobody asked the AI in this period.'
  const people = `${s.total} ${s.total === 1 ? 'question' : 'questions'} from ${s.people} ${s.people === 1 ? 'person' : 'people'}`
  return s.unanswered > 0
    ? `${people}, ${s.unanswered} without an answer`
    : `${people}, all answered`
}
