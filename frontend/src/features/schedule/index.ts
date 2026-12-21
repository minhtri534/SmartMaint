// Public API of the schedule feature (council 21/12, comment 7). Other features import from '@/features/schedule' only.
export { CalendarPage } from './pages/CalendarPage'
export { SuggestedSlots, TechnicianWeek, type PickedSlot } from './components/SlotPlanner'
export { useSlotSuggestions } from './hooks'
export { scheduleKeys } from './api'
