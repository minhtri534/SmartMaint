import { useState } from 'react'
import { Link } from 'react-router'
import { paths } from '@/app/paths'
import { assetDetailPath, caseDetailPath, planDetailPath } from '@/app/paths'
import { errorText } from '@/lib/api-error'
import {
  Card,
  EmptyBlock,
  ErrorBlock,
  Icon,
  type IconName,
  LoadingBlock,
  PanelHeader,
} from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { useAttention } from '../hooks'
import type { AttentionItem, AttentionKind } from '../types'

const KIND_LABELS: Record<AttentionKind, string> = {
  overdue_case: 'Overdue',
  long_hold: 'On hold',
  preventive_overdue: 'Maintenance late',
  frequent_failure: 'Fails often',
  extended_twice: 'Deadline moved',
  technician_declines: 'Declines',
  no_technician: 'No technician',
  not_fixed_report: 'Not fixed',
  emergency_not_acknowledged: 'Emergency',
}

/** Council 21/12: an icon per kind instead of a word column; red for what is urgent, amber for what drifts. */
const KIND_ICON: Record<AttentionKind, { icon: IconName; tone: string }> = {
  overdue_case: { icon: 'clock', tone: 'text-negative' },
  long_hold: { icon: 'calendar', tone: 'text-pill-warning-ink' },
  preventive_overdue: { icon: 'checklist', tone: 'text-pill-warning-ink' },
  frequent_failure: { icon: 'wrench', tone: 'text-pill-warning-ink' },
  extended_twice: { icon: 'arrowRight', tone: 'text-pill-warning-ink' },
  technician_declines: { icon: 'swap', tone: 'text-muted' },
  no_technician: { icon: 'users', tone: 'text-negative' },
  not_fixed_report: { icon: 'chat', tone: 'text-negative' },
  emergency_not_acknowledged: { icon: 'siren', tone: 'text-negative' },
}

function target(i: AttentionItem): string | null {
  if (i.caseId) return caseDetailPath(i.caseId)
  if (i.planId) return planDetailPath(i.planId)
  if (i.assetId) return assetDetailPath(i.assetId)
  return null
}

/**
 * F6 step ④ "Needs attention" (staff and managers), newest first: every case past its deadline, on hold over 3 days,
 * late preventive work, an asset repaired 3 times in 30 days, a deadline moved twice, a technician declining 3 jobs in a
 * week, a case left without a technician, a customer's "not fixed" report, an emergency nobody acknowledged
 * (meeting note 18/11). Shown only: F2 / F3 / F4 already sent their notifications. A home shows the first few and
 * links to the full list.
 */
export function AttentionList({
  limit,
  viewAll,
  buildingId,
}: {
  limit?: number
  viewAll?: boolean
  buildingId?: number
}) {
  const attention = useAttention(buildingId)
  const [kind, setKind] = useState<AttentionKind | null>(null)
  const [all, setAll] = useState(false)
  const items = attention.data ?? []
  // The full list (council 21/12, look E): one icon + count chip per kind filters it; a long list shows 15, then "+N more".
  const full = limit === undefined
  const kinds = (Object.keys(KIND_ICON) as AttentionKind[])
    .map((k) => ({ kind: k, count: items.filter((i) => i.kind === k).length }))
    .filter((k) => k.count > 0)
  const filtered = kind ? items.filter((i) => i.kind === kind) : items
  const cap = full ? (all ? filtered.length : 15) : limit
  const shown = filtered.slice(0, cap)

  return (
    <Card>
      <PanelHeader
        title="Needs attention"
        aside={
          attention.data && <span className="text-muted text-xs tabular-nums">{items.length}</span>
        }
      />
      {attention.isPending ? (
        <LoadingBlock rows={3} />
      ) : attention.error ? (
        <ErrorBlock
          what="the list"
          message={errorText(attention.error)}
          onRetry={() => void attention.refetch()}
        />
      ) : items.length === 0 ? (
        <EmptyBlock>Nothing needs attention.</EmptyBlock>
      ) : (
        <>
          {full && kinds.length > 1 && (
            <div className="mb-3 flex flex-wrap gap-1.5" role="group" aria-label="Filter by kind">
              {kinds.map((k) => {
                const on = kind === k.kind
                return (
                  <button
                    key={k.kind}
                    type="button"
                    aria-pressed={on}
                    title={KIND_LABELS[k.kind]}
                    onClick={() => (setKind(on ? null : k.kind), setAll(false))}
                    className={cn(
                      'flex h-8 items-center gap-1.5 rounded-full px-3 text-xs font-semibold tabular-nums transition-colors',
                      on ? 'bg-accent-soft text-accent-ink' : 'bg-active text-pill-neutral-ink',
                    )}
                  >
                    <Icon
                      name={KIND_ICON[k.kind].icon}
                      className={cn('size-3.5', !on && KIND_ICON[k.kind].tone)}
                    />
                    {k.count}
                    <span className="sr-only">{KIND_LABELS[k.kind]}</span>
                  </button>
                )
              })}
            </div>
          )}
          <ul className="flex flex-col">
            {shown.map((i, n) => {
              const to = target(i)
              const look = KIND_ICON[i.kind]
              return (
                <li
                  key={`${i.kind}-${i.caseId ?? i.assetId ?? i.technicianId ?? n}`}
                  className="border-rule flex items-center gap-3 border-b py-2.5 text-sm first:pt-0 last:border-0 last:pb-0"
                >
                  <span role="img" aria-label={KIND_LABELS[i.kind]} title={KIND_LABELS[i.kind]}>
                    <Icon name={look.icon} className={cn('size-[18px]', look.tone)} />
                  </span>
                  {to ? (
                    <Link to={to} className="min-w-0 underline-offset-2 hover:underline">
                      {i.text}
                    </Link>
                  ) : (
                    <span className="min-w-0">{i.text}</span>
                  )}
                </li>
              )
            })}
          </ul>
          {full && filtered.length > 15 && (
            <button
              type="button"
              onClick={() => setAll((v) => !v)}
              className="text-accent-ink mt-2 min-h-10 text-left text-sm font-semibold"
            >
              {all ? 'Less' : `+${filtered.length - 15} more`}
            </button>
          )}
        </>
      )}
      {!full &&
        items.length > limit &&
        (viewAll ? (
          <Link
            to={`${paths.analytics}?tab=attention`}
            className="text-muted hover:text-ink mt-3 flex items-center gap-1 text-xs font-medium tabular-nums"
          >
            +{items.length - limit} more <Icon name="arrowRight" className="size-3.5" />
          </Link>
        ) : (
          <p className="text-muted mt-3 text-xs tabular-nums">+{items.length - limit} more</p>
        ))}
    </Card>
  )
}
