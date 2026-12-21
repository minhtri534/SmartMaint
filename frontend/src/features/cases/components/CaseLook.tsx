import type { ReactNode } from 'react'
import { Icon, type IconName } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'

/**
 * Look E on the case screens (council 21/12, Leader: few words, icons and numbers): a row of icon + number pills
 * under a page title, an icon button for a row action, and an icon line instead of a label + value pair.
 * The pill itself is the building tree's TreePill.
 */

/** Pills in a row, e.g. under a page title. */
export function PillRow({ children }: { children: ReactNode }) {
  return <span className="flex flex-wrap items-center gap-1.5">{children}</span>
}

/** A red (or accent) number pill for what needs someone now, e.g. overdue cases. */
export function AlertPill({
  icon,
  value,
  label,
  tone = 'alert',
}: {
  icon: IconName
  value: ReactNode
  label: string
  tone?: 'alert' | 'accent'
}) {
  return (
    <span
      title={label}
      className={cn(
        'flex h-6 flex-none items-center gap-1 rounded-full px-2 text-xs font-semibold tabular-nums',
        tone === 'alert'
          ? 'bg-pill-negative-bg text-negative'
          : 'bg-pill-accent-bg text-pill-accent-ink',
      )}
    >
      <Icon name={icon} className="size-3.5" />
      {value}
      <span className="sr-only">{label}</span>
    </span>
  )
}

/** A row action as an icon: the words are its tooltip and its accessible name. */
export function IconAction({
  icon,
  label,
  onClick,
  danger,
  disabled,
  expanded,
  children,
}: {
  icon: IconName
  label: string
  onClick: () => void
  danger?: boolean
  disabled?: boolean
  expanded?: boolean
  /** A count next to the icon (e.g. 3 photos). */
  children?: ReactNode
}) {
  return (
    <button
      type="button"
      aria-label={label}
      title={label}
      aria-expanded={expanded}
      disabled={disabled}
      onClick={onClick}
      className={cn(
        'text-muted hover:bg-active flex h-10 min-w-10 items-center justify-center gap-1 rounded-lg px-2 text-xs font-semibold tabular-nums',
        'disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-transparent',
        danger ? 'hover:text-negative' : 'hover:text-ink',
        expanded && 'bg-active text-ink',
      )}
    >
      <Icon name={icon} className="size-4.5" />
      {children}
    </button>
  )
}

/** An icon, then the value; the label is the tooltip (replaces "Label ........ value" rows). */
export function IconLine({
  icon,
  label,
  children,
  className,
}: {
  icon: IconName
  label: string
  children: ReactNode
  className?: string
}) {
  return (
    <div className={cn('flex min-w-0 items-start gap-2.5', className)} title={label}>
      <Icon name={icon} className="text-faint mt-0.5 size-4 flex-none" />
      <span className="sr-only">{label}: </span>
      <div className="min-w-0 flex-1">{children}</div>
    </div>
  )
}
