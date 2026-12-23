import type { ReactNode } from 'react'
import type { RoomKind } from '@/features/asset-changes/types'
import { Icon, type IconName } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'

/**
 * The look of the building tree (council 21/12, the Leader picked look E): an icon tile, the name, a few icon + number
 * pills and a red dot for an open case. Shared by the Buildings page and the setup request editor.
 */
export type TreeLevel = 'building' | 'floor' | 'room'

const KIND_TILE: Record<RoomKind, { icon: IconName; box: string }> = {
  leased: { icon: 'door', box: 'bg-accent-soft text-accent-ink' },
  common: { icon: 'users', box: 'bg-chip-green/12 text-chip-green' },
  technical: { icon: 'bolt', box: 'bg-pill-warning-bg text-pill-warning-ink' },
}

export function TreeTile({
  level,
  kind,
  icon,
  small = false,
}: {
  level?: TreeLevel
  kind?: RoomKind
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
          : KIND_TILE[kind ?? 'leased']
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

/** The colours of the room kinds, under a list of rooms. */
export function RoomKindLegend() {
  const items: [string, string][] = [
    ['bg-accent', 'Leased'],
    ['bg-chip-green', 'Common'],
    ['bg-pill-warning-ink', 'Technical'],
    ['bg-negative rounded-full', 'Open case'],
  ]
  return (
    <div className="text-muted flex flex-wrap gap-4 text-xs">
      {items.map(([dot, label]) => (
        <span key={label} className="flex items-center gap-1.5">
          <span className={cn('size-2.5 rounded-[3px]', dot)} />
          {label}
        </span>
      ))}
    </div>
  )
}
