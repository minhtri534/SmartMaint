import { motion, useReducedMotion } from 'motion/react'
import { EmptyBlock, Icon, type IconName } from '@/shared/ui'
import { percent } from '../format'
import type { Overview } from '../types'

const KINDS: { key: keyof Overview['mix']; label: string; icon: IconName; color: string }[] = [
  { key: 'preventive', label: 'Preventive', icon: 'calendar', color: 'var(--color-accent)' },
  { key: 'incident', label: 'Incident', icon: 'wrench', color: 'var(--color-chip-orange)' },
  { key: 'emergency', label: 'Emergency', icon: 'siren', color: 'var(--color-negative)' },
]

/**
 * Planned vs reactive (council 21/12): the work orders completed in the period by kind, the planned share in the
 * middle. One icon and one number per kind, no caption.
 */
export function WorkMix({
  mix,
  plannedRate,
}: {
  mix: Overview['mix']
  plannedRate: number | null
}) {
  const reduce = useReducedMotion()
  const total = mix.preventive + mix.incident + mix.emergency
  if (total === 0) return <EmptyBlock>No work order completed.</EmptyBlock>
  const r = 52
  const circ = 2 * Math.PI * r
  const lengths = KINDS.map((k) => (mix[k.key] / total) * circ)
  const starts = lengths.map((_, i) => lengths.slice(0, i).reduce((a, b) => a + b, 0))
  return (
    <div className="flex items-center gap-5">
      <div
        className="relative size-[132px] flex-none"
        title="Preventive work orders ÷ all work orders completed, this period"
      >
        <svg viewBox="0 0 132 132" className="size-full -rotate-90" aria-hidden="true">
          <circle cx="66" cy="66" r={r} fill="none" stroke="var(--color-rule)" strokeWidth="16" />
          {KINDS.map((k, i) => {
            const len = lengths[i]!
            if (len === 0) return null
            return (
              <motion.circle
                key={k.key}
                cx="66"
                cy="66"
                r={r}
                fill="none"
                stroke={k.color}
                strokeWidth="16"
                strokeDasharray={`${Math.max(0, len - 3)} ${circ}`}
                strokeDashoffset={-starts[i]!}
                initial={reduce ? false : { opacity: 0 }}
                animate={{ opacity: 1 }}
                transition={{ duration: 0.4, delay: 0.2 + i * 0.12 }}
              />
            )
          })}
        </svg>
        <div className="absolute inset-0 grid place-items-center text-center">
          <div>
            <div className="text-[24px] leading-7 font-semibold tabular-nums">
              {percent(plannedRate)}
            </div>
            <div className="text-muted text-[11px]">planned</div>
          </div>
        </div>
      </div>
      <ul className="flex min-w-0 flex-1 flex-col gap-2.5 text-[13px]">
        {KINDS.map((k) => (
          <li key={k.key} className="flex items-center gap-2" title={k.label}>
            <span className="size-2.5 flex-none rounded-full" style={{ background: k.color }} />
            <Icon name={k.icon} className="text-muted size-4" />
            <span className="min-w-0 flex-1 truncate">{k.label}</span>
            <span className="font-semibold tabular-nums">{mix[k.key]}</span>
          </li>
        ))}
      </ul>
    </div>
  )
}
