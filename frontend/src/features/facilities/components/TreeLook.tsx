import type { ReactNode } from 'react'
import { Icon, type IconName } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'

/**
 * The look of the building tree (council 21/12, the Leader picked look E): an icon tile, the name, a few icon + number
 * pills and a red dot for an open case. Shared by the Buildings page and the setup request editor.
 */
export type TreeLevel = 'building' | 'floor' | 'room'

export function TreeTile({
  level,
  icon,
  small = false,
}: {
  level?: TreeLevel
  icon?: IconName
  /** In a row of the explorer tree. */
  small?: boolean
}) {
  const tile =
    icon !== undefined
      ? { icon, box: 'bg-accent-soft text-accent-ink' }
      : level === 'building'
        ? { icon: 'building' as const, box: 'bg-accent-soft text-accent-ink' }
        : level === 'floor'
          ? { icon: 'layers' as const, box: 'bg-active text-muted' }
          : { icon: 'door' as const, box: 'bg-accent-soft text-accent-ink' }
  return (
    // taste-skill-ignore: the Leader asked for icon tiles on the building tree (council 21/12, look E)
    <span
      className={cn(
        'flex flex-none items-center justify-center',
        small ? 'size-7 rounded-lg' : 'size-10 rounded-xl',
        tile.box,
      )}
    >
      <Icon name={tile.icon} className={small ? 'size-4' : 'size-5'} />
    </span>
  )
}

export function TreeDot({ tone, label }: { tone: 'alert' | 'change' | 'ok'; label: string }) {
  return (
    <span
      role="img"
      aria-label={label}
      title={label}
      className={cn(
        'size-2 flex-none rounded-full',
        tone === 'alert' ? 'bg-negative' : tone === 'change' ? 'bg-accent' : 'bg-positive',
      )}
    />
  )
}

export function TreePill({
  icon,
  value,
  label,
}: {
  icon: IconName
  value: ReactNode
  label: string
}) {
  return (
    <span
      title={label}
      className="bg-active text-pill-neutral-ink flex h-6 flex-none items-center gap-1 rounded-full px-2 text-xs font-semibold tabular-nums"
    >
      <Icon name={icon} className="text-muted size-3.5" />
      {value}
      <span className="sr-only">{label}</span>
    </span>
  )
}

/** What the red dot means, under the tree. */
export function TreeLegend() {
  return (
    <p className="text-muted flex items-center gap-1.5 text-xs">
      <span className="bg-negative size-2 rounded-full" />
      Open case
    </p>
  )
}
