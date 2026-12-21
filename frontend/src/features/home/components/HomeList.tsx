import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { caseDetailPath } from '@/app/paths'
import { CHIP_CLASSES, groupOf, groupStyle, StatusBadge, type CaseSummary } from '@/features/cases'
import { EmptyBlock, Icon } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'

/*
 * The home lists in look E (council 21/12, comment 9): an icon tile for the kind of work, the title, a few icon + value
 * pills, the status, then "+N more" when the list is longer than the card.
 */

/** A small icon + value pill; `tone="alert"` paints it red (late work). */
export function HomePill({
  icon,
  value,
  label,
  tone,
}: {
  icon: Parameters<typeof Icon>[0]['name']
  value: ReactNode
  label: string
  tone?: 'alert'
}) {
  return (
    <span
      title={label}
      className={cn(
        'flex h-6 max-w-44 min-w-0 flex-none items-center gap-1 rounded-full px-2 text-xs font-semibold tabular-nums',
        tone === 'alert'
          ? 'bg-pill-negative-bg text-pill-negative-ink'
          : 'bg-active text-pill-neutral-ink',
      )}
    >
      <Icon name={icon} className={cn('size-3.5', tone !== 'alert' && 'text-muted')} />
      <span className="truncate">{value}</span>
      <span className="sr-only">{label}</span>
    </span>
  )
}

/** The kind of work as a tinted icon tile (the service group of the case). */
export function KindTile({ c }: { c: CaseSummary }) {
  const kind = groupStyle(groupOf(c.serviceTypeName))
  return (
    <span
      title={groupOf(c.serviceTypeName)}
      className={cn('grid size-10 flex-none place-items-center rounded-xl', CHIP_CLASSES[kind.hue])}
    >
      <Icon name={kind.icon} className="size-5" />
    </span>
  )
}

/** "+3 more" under a list cut short; opens the full list. */
export function MoreLink({ count, to }: { count: number; to: string }) {
  if (count <= 0) return null
  return (
    <Link
      to={to}
      className="text-accent-ink mt-2 flex min-h-10 items-center gap-1 text-sm font-semibold underline-offset-2 hover:underline"
    >
      +{count} more
      <Icon name="arrowRight" className="size-3.5" />
    </Link>
  )
}

/** A short case list: kind tile, title, pills, status; at most `limit` rows, then "+N more". */
export function CaseList({
  rows,
  pills,
  empty,
  limit = 5,
  moreTo,
}: {
  rows: CaseSummary[]
  pills: (c: CaseSummary) => ReactNode
  empty: string
  limit?: number
  moreTo: string
}) {
  if (rows.length === 0) return <EmptyBlock>{empty}</EmptyBlock>
  return (
    <>
      <ul className="flex flex-col">
        {rows.slice(0, limit).map((c) => (
          <li key={c.id} className="border-rule border-b last:border-0">
            <Link to={caseDetailPath(c.id)} className="group flex min-h-14 items-center gap-3 py-2">
              <KindTile c={c} />
              <span className="min-w-0 flex-1">
                <span className="block truncate font-medium underline-offset-2 group-hover:underline">
                  {c.title}
                </span>
                {/* phone: the pills wrap under the title */}
                <span className="mt-1 flex flex-wrap gap-1.5 sm:hidden">{pills(c)}</span>
              </span>
              <span className="hidden flex-none items-center gap-1.5 sm:flex">{pills(c)}</span>
              <StatusBadge status={c.status} />
              <Icon name="chevron" className="text-muted hidden size-4 sm:block" />
            </Link>
          </li>
        ))}
      </ul>
      <MoreLink count={rows.length - limit} to={moreTo} />
    </>
  )
}
