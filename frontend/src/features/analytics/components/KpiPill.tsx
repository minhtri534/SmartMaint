import type { ReactNode } from 'react'
import { Icon, type IconName } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'

export type PillTone = 'neutral' | 'alert' | 'warn' | 'ok'

const TONE: Record<PillTone, { box: string; icon: string }> = {
  neutral: { box: 'bg-active text-pill-neutral-ink', icon: 'text-muted' },
  alert: { box: 'bg-pill-negative-bg text-pill-negative-ink', icon: '' },
  warn: { box: 'bg-pill-warning-bg text-pill-warning-ink', icon: '' },
  ok: { box: 'bg-pill-positive-bg text-pill-positive-ink', icon: '' },
}

/**
 * An icon + number pill (council 21/12: numbers and icons instead of words). The label is the tooltip and is read by
 * screen readers; the pill itself shows only the icon and the figure.
 */
export function KpiPill({
  icon,
  value,
  label,
  tone = 'neutral',
}: {
  icon: IconName
  value: ReactNode
  label: string
  tone?: PillTone
}) {
  const t = TONE[tone]
  return (
    <span
      title={label}
      className={cn(
        'flex h-6 flex-none items-center gap-1 rounded-full px-2 text-xs font-semibold tabular-nums',
        t.box,
      )}
    >
      <Icon name={icon} className={cn('size-3.5', t.icon)} />
      {value}
      <span className="sr-only">{label}</span>
    </span>
  )
}
