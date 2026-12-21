import { useState } from 'react'
import { Icon } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { useSchedule, useSlotExplanation, useSlotSuggestions } from '../hooks'
import { initials } from '../look'
import type { SlotRequest, SlotSuggestion } from '../types'
import { addDays, dayKey, formatSlot, formatWeekday, sameDay, weekDays, weekStart } from '../week'
import { DayTrack, KindLegend } from './DayTrack'

/** A picked slot: who and when (ISO). */
export interface PickedSlot {
  technicianId: number
  start: string
  end: string
}

/**
 * Council 21/12 (comment 7): the best three technicians with their first free slot, as chips. The template reason of
 * the first one shows at once; the AI's sentence replaces it when it comes (and only if it explains the same slot).
 * Clicking a chip picks the technician and fills the planned start / end.
 */
export function SuggestedSlots({
  caseId,
  value,
  onPick,
}: {
  caseId: number
  value: PickedSlot | null
  onPick: (slot: PickedSlot) => void
}) {
  const request: SlotRequest = { caseId }
  const query = useSlotSuggestions(request)
  const best = query.data?.suggestions[0]
  const ai = useSlotExplanation(best ? request : null)
  const sentence =
    ai.data?.available &&
    ai.data.technicianId === best?.technicianId &&
    ai.data.start === best?.start
      ? ai.data.sentence
      : null

  if (query.isPending) {
    return <div className="bg-raised h-9 w-64 rounded-full" aria-busy="true" aria-label="Loading" />
  }
  if (query.error || !query.data || query.data.suggestions.length === 0) return null

  return (
    <div className="flex flex-col gap-2">
      <div className="flex flex-wrap items-center gap-2">
        <span className="text-muted flex items-center gap-1 text-xs font-medium">
          <Icon name="bolt" className="size-3.5" />
          Suggested
        </span>
        {query.data.suggestions.map((s, i) => (
          <SlotChip
            key={`${s.technicianId}-${s.start}`}
            suggestion={s}
            best={i === 0}
            on={isPicked(value, s)}
            onClick={() => onPick({ technicianId: s.technicianId, start: s.start, end: s.end })}
          />
        ))}
      </div>
      {best && (
        <p className="text-muted flex items-start gap-1.5 text-[13px]">
          {sentence && <Icon name="chat" className="text-accent mt-0.5 size-3.5" />}
          <span>{sentence ?? best.reason}</span>
        </p>
      )}
    </div>
  )
}

function SlotChip({
  suggestion: s,
  best,
  on,
  onClick,
}: {
  suggestion: SlotSuggestion
  best: boolean
  on: boolean
  onClick: () => void
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={on}
      title={s.reason}
      className={cn(
        'flex h-8 items-center gap-2 rounded-full border pr-3 pl-1 text-[13px] transition-colors duration-150',
        on
          ? 'border-accent bg-accent-soft text-accent-ink'
          : 'border-border bg-surface hover:bg-raised',
      )}
    >
      <span
        className={cn(
          'flex size-6 items-center justify-center rounded-full text-[10px] font-semibold',
          best ? 'bg-accent text-on-accent' : 'bg-active text-pill-neutral-ink',
        )}
      >
        {initials(s.fullName)}
      </span>
      <span className="font-medium">{s.fullName.split(' ').slice(-1)[0]}</span>
      <span className="text-muted tabular-nums">{formatSlot(s.start)}</span>
      {s.fits && <Icon name="wrench" className="text-positive size-3.5" />}
    </button>
  )
}

const isPicked = (value: PickedSlot | null, s: SlotSuggestion) =>
  value !== null &&
  value.technicianId === s.technicianId &&
  new Date(value.start).getTime() === new Date(s.start).getTime()

/**
 * The chosen technician's week as a compact strip (Mon-Sat), the planned window drawn on it, and his next free slots
 * as chips. Clicking a chip fills the planned start / end.
 */
export function TechnicianWeek({
  caseId,
  technicianId,
  planned,
  onPick,
}: {
  caseId: number
  technicianId: number
  planned: { start: string; end: string } | null
  onPick: (slot: PickedSlot) => void
}) {
  const [today] = useState(() => new Date())
  const monday = weekStart(planned ? new Date(planned.start) : today)
  const days = weekDays(monday).slice(0, 6)
  const week = useSchedule(dayKey(monday), dayKey(addDays(monday, 6)), technicianId)
  const slots = useSlotSuggestions({ caseId, technicianId })
  const row = week.data?.technicians.find((t) => t.id === technicianId)

  return (
    <div className="border-border rounded-card flex flex-col gap-3 border p-3">
      <div className="grid grid-cols-6 gap-1.5">
        {days.map((d) => (
          <div key={d.toISOString()} className="flex min-w-0 flex-col gap-1">
            <span
              className={cn(
                'text-[11px]',
                sameDay(d, today) ? 'text-accent-ink font-semibold' : 'text-muted',
              )}
            >
              {formatWeekday(d)} {d.getDate()}
            </span>
            <DayTrack day={d} blocks={row?.blocks ?? []} slot={planned} compact />
          </div>
        ))}
      </div>
      {slots.data && slots.data.suggestions.length > 0 && (
        <div className="flex flex-wrap items-center gap-1.5">
          <Icon name="clock" className="text-muted size-3.5" />
          {slots.data.suggestions.map((s) => {
            const on =
              planned !== null && new Date(planned.start).getTime() === new Date(s.start).getTime()
            return (
              <button
                key={s.start}
                type="button"
                aria-pressed={on}
                title={s.reason}
                onClick={() => onPick({ technicianId, start: s.start, end: s.end })}
                className={cn(
                  'h-7 rounded-full border px-2.5 text-xs tabular-nums transition-colors duration-150',
                  on
                    ? 'border-accent bg-accent-soft text-accent-ink'
                    : 'border-border hover:bg-raised',
                )}
              >
                {formatSlot(s.start)}
              </button>
            )
          })}
        </div>
      )}
      <KindLegend />
    </div>
  )
}
