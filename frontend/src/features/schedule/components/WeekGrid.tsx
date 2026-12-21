import { useState } from 'react'
import { TreePill } from '@/features/facilities/components/TreeLook'
import { Button } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { initials } from '../look'
import type { TechnicianSchedule } from '../types'
import { formatDayMonth, formatWeekday, sameDay, weekDays } from '../week'
import { DayTrack } from './DayTrack'

/** Rows shown before "+N more". */
const SHOWN_ROWS = 8

/**
 * The week of every technician (council 21/12, comment 7): one row each, Monday to Saturday as columns (Sunday only
 * when a job falls on it), compact coloured bars with tooltips instead of text.
 */
export function WeekGrid({
  monday,
  technicians,
}: {
  monday: Date
  technicians: TechnicianSchedule[]
}) {
  const [all, setAll] = useState(false)
  const days = weekDays(monday)
  const sunday = days[6]!
  const sundayUsed = technicians.some((t) =>
    t.blocks.some((b) => sameDay(new Date(b.start), sunday)),
  )
  const shownDays = sundayUsed ? days : days.slice(0, 6)
  const [today] = useState(() => new Date())
  const rows = all ? technicians : technicians.slice(0, SHOWN_ROWS)
  const columns = `minmax(150px,190px) repeat(${shownDays.length}, minmax(84px, 1fr))`

  return (
    <div className="flex flex-col gap-2">
      <div className="overflow-x-auto">
        <div
          className="grid min-w-[680px] gap-x-2 gap-y-3"
          style={{ gridTemplateColumns: columns }}
        >
          <span />
          {shownDays.map((d) => {
            const isToday = sameDay(d, today)
            return (
              <div
                key={d.toISOString()}
                className={cn(
                  'flex items-baseline gap-1.5 text-xs',
                  isToday ? 'text-accent-ink font-semibold' : 'text-muted',
                )}
              >
                {formatWeekday(d)}
                <span className="tabular-nums">{formatDayMonth(d)}</span>
              </div>
            )
          })}
          {rows.map((t) => (
            <Row key={t.id} technician={t} days={shownDays} />
          ))}
        </div>
      </div>
      {technicians.length > SHOWN_ROWS && (
        <div>
          <Button variant="ghost" className="-ml-3" onClick={() => setAll(!all)}>
            {all ? 'Show less' : `+${technicians.length - SHOWN_ROWS} more`}
          </Button>
        </div>
      )}
    </div>
  )
}

function Row({ technician: t, days }: { technician: TechnicianSchedule; days: Date[] }) {
  return (
    <>
      <div
        className="flex min-w-0 items-center gap-2"
        title={t.specialties.join(', ') || undefined}
      >
        <span className="bg-accent-soft text-accent-ink flex size-7 flex-none items-center justify-center rounded-full text-[11px] font-semibold">
          {initials(t.fullName)}
        </span>
        <span className="min-w-0 truncate text-sm font-medium">{t.fullName}</span>
        <TreePill icon="clock" value={`${t.bookedHours} h`} label="Booked this week" />
      </div>
      {days.map((d) => (
        <DayTrack key={d.toISOString()} day={d} blocks={t.blocks} />
      ))}
    </>
  )
}
