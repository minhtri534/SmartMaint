/**
 * Week arithmetic for the calendar, in the viewer's time zone (the buildings are in Vietnam, and so are the users).
 * Working hours match the API (ScheduleRules.cs): 08:00-17:00, Monday to Saturday.
 */
export const DAY_START_HOUR = 8
export const DAY_END_HOUR = 17
const DAY_MS = 24 * 60 * 60 * 1000

/** The Monday 00:00 of the week of `date`. */
export function weekStart(date: Date): Date {
  const d = new Date(date.getFullYear(), date.getMonth(), date.getDate())
  d.setDate(d.getDate() - ((d.getDay() + 6) % 7))
  return d
}

export function addDays(date: Date, days: number): Date {
  const d = new Date(date)
  d.setDate(d.getDate() + days)
  return d
}

/** yyyy-mm-dd of a local day (what the API's DateOnly expects). */
export function dayKey(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

export function sameDay(a: Date, b: Date): boolean {
  return dayKey(a) === dayKey(b)
}

/** The 7 days from Monday; Sunday is shown only when something falls on it. */
export function weekDays(monday: Date): Date[] {
  return Array.from({ length: 7 }, (_, i) => addDays(monday, i))
}

const weekday = new Intl.DateTimeFormat('en-GB', { weekday: 'short' })
const dayMonth = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short' })
const time = new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit' })

export const formatWeekday = (d: Date) => weekday.format(d)
export const formatDayMonth = (d: Date) => dayMonth.format(d)
export const formatClock = (iso: string) => time.format(new Date(iso))

/** "21 – 27 Dec". */
export function formatWeekRange(monday: Date): string {
  const sunday = addDays(monday, 6)
  return monday.getMonth() === sunday.getMonth()
    ? `${monday.getDate()} – ${dayMonth.format(sunday)}`
    : `${dayMonth.format(monday)} – ${dayMonth.format(sunday)}`
}

/** A slot as a chip label: "Today 15:00", "Tomorrow 08:00", "Tue 08:00" (this week) or "Tue 29 Dec 08:00". */
export function formatSlot(iso: string, now = new Date()): string {
  const at = new Date(iso)
  const days = Math.round((startOfDay(at) - startOfDay(now)) / DAY_MS)
  const clock = time.format(at)
  if (days === 0) return `Today ${clock}`
  if (days === 1) return `Tomorrow ${clock}`
  if (days > 1 && days < 7) return `${weekday.format(at)} ${clock}`
  return `${weekday.format(at)} ${dayMonth.format(at)} ${clock}`
}

const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()

/**
 * Where a block sits inside one day's working hours, as percentages of the track (clipped to 08:00-17:00).
 * null when it does not touch that day's working hours.
 */
export function placeInDay(day: Date, startIso: string, endIso: string) {
  const open = new Date(day.getFullYear(), day.getMonth(), day.getDate(), DAY_START_HOUR).getTime()
  const close = new Date(day.getFullYear(), day.getMonth(), day.getDate(), DAY_END_HOUR).getTime()
  const start = Math.max(new Date(startIso).getTime(), open)
  const end = Math.min(new Date(endIso).getTime(), close)
  if (end <= start) return null
  const span = close - open
  return { left: ((start - open) / span) * 100, width: ((end - start) / span) * 100 }
}
