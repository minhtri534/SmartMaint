import type { IconName } from '@/shared/ui'
import { BLOCK_KIND_LABELS, type BlockKind, type ScheduleBlock } from './types'
import { formatClock } from './week'

/** Colour and icon of each kind of job (council 21/12: colour and icon instead of words). */
export const KIND_LOOK: Record<BlockKind, { icon: IconName; bar: string; chip: string }> = {
  repair: { icon: 'wrench', bar: 'bg-accent', chip: 'bg-pill-accent-bg text-pill-accent-ink' },
  preventive: {
    icon: 'checklist',
    bar: 'bg-positive',
    chip: 'bg-pill-positive-bg text-pill-positive-ink',
  },
  emergency: {
    icon: 'siren',
    bar: 'bg-negative',
    chip: 'bg-pill-negative-bg text-pill-negative-ink',
  },
}

/** The tooltip of a block: everything the block itself does not say. */
export function blockTip(b: ScheduleBlock): string {
  const when = b.timed ? `${formatClock(b.start)}–${formatClock(b.end)}` : 'Due this day'
  return [b.code, when, BLOCK_KIND_LABELS[b.kind], b.title ?? 'Other building']
    .filter(Boolean)
    .join(' · ')
}

/** Two letters for the avatar: "Nguyen Van Duc" -> "ND". */
export function initials(name: string): string {
  const words = name.trim().split(/\s+/)
  const last = words.length > 1 ? (words.at(-1)?.[0] ?? '') : ''
  return ((words[0]?.[0] ?? '') + last).toUpperCase()
}
