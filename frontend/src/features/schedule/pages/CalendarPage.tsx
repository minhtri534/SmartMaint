import { useState } from 'react'
import { useKeptState } from '@/shared/utils/trail'
import { useAuth } from '@/features/auth'
import { Button, Card, EmptyBlock, ErrorBlock, Icon, LoadingBlock, PageHeader } from '@/shared/ui'
import { KindLegend } from '../components/DayTrack'
import { WeekGrid } from '../components/WeekGrid'
import { useSchedule } from '../hooks'
import { addDays, dayKey, formatWeekRange, sameDay, weekStart } from '../week'

/**
 * Council 21/12 (comment 7): the technicians' calendar. Staff and managers see every technician's week; a technician
 * sees his own. Blocks come from the cases (repairs, preventive work, emergencies); hover one for its details.
 */
export function CalendarPage() {
  const { user } = useAuth()
  const [thisMonday] = useState(() => weekStart(new Date()))
  // Kept with the page: back from a case shows the week it was opened from (team note 23/12).
  const [day, setDay] = useKeptState('monday', () => dayKey(thisMonday))
  const monday = new Date(`${day}T00:00:00`)
  const setMonday = (date: Date) => setDay(dayKey(date))
  const from = dayKey(monday)
  const to = dayKey(addDays(monday, 6))
  const query = useSchedule(from, to)
  const thisWeek = sameDay(monday, thisMonday)

  const switcher = (
    <div className="flex items-center gap-1">
      <Button
        variant="ghost"
        aria-label="Previous week"
        title="Previous week"
        onClick={() => setMonday(addDays(monday, -7))}
      >
        <Icon name="back" />
      </Button>
      <span className="min-w-28 text-center text-sm font-medium tabular-nums">
        {formatWeekRange(monday)}
      </span>
      <Button
        variant="ghost"
        aria-label="Next week"
        title="Next week"
        onClick={() => setMonday(addDays(monday, 7))}
      >
        <Icon name="chevron" />
      </Button>
      {!thisWeek && (
        <Button variant="secondary" onClick={() => setMonday(thisMonday)}>
          Today
        </Button>
      )}
    </div>
  )

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title={user?.role === 'technician' ? 'My calendar' : 'Calendar'}
        actions={switcher}
      />
      <Card className="flex flex-col gap-4">
        {query.error ? (
          <ErrorBlock
            what="the calendar"
            message={query.error.message}
            onRetry={() => void query.refetch()}
          />
        ) : !query.data ? (
          <LoadingBlock rows={5} />
        ) : query.data.technicians.length === 0 ? (
          <EmptyBlock>No active technician.</EmptyBlock>
        ) : (
          <>
            <WeekGrid monday={monday} technicians={query.data.technicians} />
            <KindLegend />
          </>
        )}
      </Card>
    </div>
  )
}
