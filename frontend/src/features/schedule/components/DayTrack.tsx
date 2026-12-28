import { Link } from 'react-router'
import { caseDetailPath } from '@/app/paths'
import { Icon } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { blockTip, KIND_LOOK } from '../look'
import { BLOCK_KIND_LABELS, type BlockKind, type ScheduleBlock } from '../types'
import { placeInDay, sameDay } from '../week'

/**
 * One day of one technician: a track of the working hours (08:00-17:00) with the timed jobs as coloured bars, and the
 * jobs without a time (preventive work due that day, or outside the hours) as small icon chips, all inside the one
 * frame of the day (Leader 28/12). `slot` draws the window being planned as a dashed outline.
 */
export function DayTrack({
  day,
  blocks,
  slot,
  compact = false,
}: {
  day: Date
  blocks: ScheduleBlock[]
  slot?: { start: string; end: string } | null
  compact?: boolean
}) {
  const placed = blocks
    .filter((b) => b.timed)
    .map((b) => ({ b, at: placeInDay(day, b.start, b.end) }))
    .filter((p) => p.at !== null)
  const loose = blocks.filter(
    (b) =>
      sameDay(new Date(b.start), day) && (!b.timed || placeInDay(day, b.start, b.end) === null),
  )
  const window = slot ? placeInDay(day, slot.start, slot.end) : null
  const timed = placed.length > 0 || window !== null || loose.length === 0

  return (
    <div
      className={cn(
        'bg-raised flex min-w-0 flex-col justify-center rounded-md',
        compact ? 'min-h-6' : 'min-h-8',
      )}
    >
      {timed && (
        <div className={cn('relative', compact ? 'h-6' : 'h-8')}>
          {/* midday mark, so the eye finds morning and afternoon */}
          <span className="bg-rule absolute inset-y-1 left-1/2 w-px" aria-hidden="true" />
          {placed.map(({ b, at }) => (
            <Bar key={b.caseId} block={b} left={at!.left} width={at!.width} compact={compact} />
          ))}
          {window && (
            <span
              title="Planned"
              className="border-accent absolute inset-y-0 rounded-md border-2 border-dashed"
              style={{ left: `${window.left}%`, width: `${window.width}%` }}
            />
          )}
        </div>
      )}
      {loose.length > 0 && (
        <div className={cn('flex flex-wrap items-center gap-1 px-1', timed ? 'pb-1' : 'py-0.5')}>
          {loose.slice(0, 3).map((b) => (
            <BlockChip key={b.caseId} block={b} />
          ))}
          {loose.length > 3 && (
            <span className="text-muted text-[11px] tabular-nums">+{loose.length - 3}</span>
          )}
        </div>
      )}
    </div>
  )
}

function Bar({
  block: b,
  left,
  width,
  compact,
}: {
  block: ScheduleBlock
  left: number
  width: number
  compact: boolean
}) {
  const look = KIND_LOOK[b.kind]
  const tip = blockTip(b)
  const className = cn(
    'absolute inset-y-1 flex min-w-1.5 items-center justify-center overflow-hidden rounded text-white',
    look.bar,
    b.mine && 'hover:opacity-85',
  )
  const style = { left: `${left}%`, width: `${width}%` }
  const icon = !compact && width >= 18 && <Icon name={look.icon} className="size-3.5" />
  return b.mine ? (
    <Link
      to={caseDetailPath(b.caseId)}
      title={tip}
      aria-label={tip}
      className={className}
      style={style}
    >
      {icon}
    </Link>
  ) : (
    <span role="img" title={tip} aria-label={tip} className={className} style={style}>
      {icon}
    </span>
  )
}

function BlockChip({ block: b }: { block: ScheduleBlock }) {
  const look = KIND_LOOK[b.kind]
  const tip = blockTip(b)
  const className = cn('flex size-5 items-center justify-center rounded-full', look.chip)
  return b.mine ? (
    <Link to={caseDetailPath(b.caseId)} title={tip} aria-label={tip} className={className}>
      <Icon name={look.icon} className="size-3" />
    </Link>
  ) : (
    <span role="img" title={tip} aria-label={tip} className={className}>
      <Icon name={look.icon} className="size-3" />
    </span>
  )
}

/** The three kinds, under a calendar. */
export function KindLegend() {
  return (
    <div className="text-muted flex flex-wrap gap-4 text-xs">
      {(Object.keys(KIND_LOOK) as BlockKind[]).map((kind) => (
        <span key={kind} className="flex items-center gap-1.5">
          <span className={cn('size-2.5 rounded-[3px]', KIND_LOOK[kind].bar)} />
          {BLOCK_KIND_LABELS[kind]}
        </span>
      ))}
      <span className="flex items-center gap-1.5">
        <span className="border-accent size-2.5 rounded-[3px] border border-dashed" />
        Planned
      </span>
    </div>
  )
}
