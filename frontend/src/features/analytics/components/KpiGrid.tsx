import type { ReactNode } from 'react'
import { TreeTile } from '@/features/facilities/components/TreeLook'
import { CountUp, Rise, type IconName } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { compactVnd, hours, minutes, percent } from '../format'
import type { Overview } from '../types'
import { KpiPill } from './KpiPill'

/** Best-in-class line the sources give for the rate KPIs (SMRP, Facilio): 90%. */
const TARGET = 0.9

interface Tile {
  key: string
  icon: IconName
  label: string
  value: ReactNode
  /** The formula, one line: the tooltip, never text on the card (council 21/12). */
  formula: string
  pills?: ReactNode
  alert?: boolean
}

/** A pill with the 90% target: green when met, amber when not; none while there is nothing to measure. */
function targetPill(rate: number | null | undefined, what: string) {
  if (rate === null || rate === undefined) return null
  const met = rate >= TARGET
  return (
    <KpiPill
      icon="target"
      value={`${TARGET * 100}%`}
      tone={met ? 'ok' : 'warn'}
      label={`Target ${TARGET * 100}% ${what}: ${met ? 'met' : 'not met yet'}`}
    />
  )
}

/**
 * The manager's headline KPIs (council 21/12, comment 8), shared by the Manager home and the Analytics overview: an
 * icon, a short name, one big number and at most a pill or two. Each formula sits in the tile's tooltip. The staff see
 * the first six (cost and rating are for managers).
 */
export function KpiGrid({ o, isManager }: { o: Overview; isManager: boolean }) {
  const c = o.current
  const b = o.backlog
  const tiles: Tile[] = [
    {
      key: 'open',
      icon: 'queue',
      label: 'Open',
      value: b.open,
      formula: 'Work not finished now. Red: past its deadline. Grey: incidents open over 7 days.',
      pills: (
        <>
          {b.late > 0 && (
            <KpiPill
              icon="clock"
              value={b.late}
              tone="alert"
              label={`${b.late} past the deadline`}
            />
          )}
          {b.aged > 0 && (
            <KpiPill icon="calendar" value={b.aged} label={`${b.aged} open over 7 days`} />
          )}
        </>
      ),
    },
    {
      key: 'sla',
      icon: 'shieldCheck',
      label: 'SLA met',
      value: percent(c.onTimeRate),
      formula: 'Done by the deadline ÷ (done + still open past the deadline), this period.',
      pills: targetPill(c.onTimeRate, 'of deadlines met'),
    },
    {
      key: 'response',
      icon: 'bell',
      label: 'First response',
      value: minutes(c.avgFirstResponseMinutes),
      formula: 'Average: report → first staff decision (an emergency: → acknowledged).',
      pills: o.emergency.avgAcknowledgeMinutes !== null && (
        <KpiPill
          icon="siren"
          value={minutes(o.emergency.avgAcknowledgeMinutes)}
          tone="alert"
          label={`Emergencies acknowledged in ${minutes(o.emergency.avgAcknowledgeMinutes)} on average`}
        />
      ),
    },
    {
      key: 'mttr',
      icon: 'wrench',
      label: 'MTTR',
      value: hours(c.avgResolutionHours),
      formula: 'Mean time to repair: start of work → reported done, average.',
    },
    {
      key: 'pm',
      icon: 'calendar',
      label: 'PM on time',
      value: percent(o.preventive.onTimeRate),
      formula: 'Preventive work orders done by their due time ÷ those due this period.',
      pills: targetPill(o.preventive.onTimeRate, 'of preventive work on time'),
    },
    {
      key: 'ftf',
      icon: 'checkCircle',
      label: 'First-time fix',
      value: percent(c.firstTimeFixRate ?? null),
      formula: 'Done and never reopened (no accepted "not fixed" report) ÷ done, this period.',
      pills: targetPill(c.firstTimeFixRate, 'fixed the first time'),
    },
    ...(isManager
      ? [
          {
            key: 'cost',
            icon: 'money' as const,
            label: 'Cost (VND)',
            value: compactVnd(o.costTotal),
            formula: 'All cost lines of the work orders completed this period.',
            pills: o.costPerWorkOrder !== null && (
              <KpiPill
                icon="requests"
                value={compactVnd(o.costPerWorkOrder)}
                label={`${compactVnd(o.costPerWorkOrder)} VND per work order`}
              />
            ),
          },
          {
            key: 'rating',
            icon: 'star' as const,
            label: 'Rating',
            value: c.avgRating === null ? '—' : c.avgRating.toFixed(1),
            formula: 'Average stars customers gave, this period (out of 5).',
            pills: c.ratings > 0 && (
              <KpiPill
                icon="users"
                value={c.ratings}
                label={`${c.ratings} ${c.ratings === 1 ? 'rating' : 'ratings'}`}
              />
            ),
          },
        ]
      : []),
  ]

  return (
    <div className="grid grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-4">
      {tiles.map((t, i) => (
        <Rise key={t.key} index={i} className="h-full">
          <div title={t.formula} className="card-soft rounded-card flex h-full flex-col gap-3 p-4">
            <div className="flex items-center gap-2.5">
              <TreeTile icon={t.icon} />
              <span className="min-w-0 truncate text-[13.5px] font-semibold">{t.label}</span>
            </div>
            <div className="mt-auto flex flex-wrap items-end justify-between gap-2">
              <span
                className={cn(
                  'text-[26px] leading-8 font-semibold tracking-[-0.03em] tabular-nums sm:text-[28px]',
                  t.alert && 'text-negative',
                )}
              >
                <CountUp value={t.value} />
              </span>
              <span className="flex flex-wrap items-center gap-1.5">{t.pills}</span>
            </div>
            <span className="sr-only">{t.formula}</span>
          </div>
        </Rise>
      ))}
    </div>
  )
}
