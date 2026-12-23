import { useEffect, useLayoutEffect, useState, type Dispatch, type SetStateAction } from 'react'
import { useLocation, useNavigationType } from 'react-router'

/**
 * Where the user came from (team note 23/12: opening a case from the calendar must lead back to that week). The browser
 * history only knows how to go back; a "back" link must also say where to. So the address of each history entry is
 * kept for the tab, by its place in the history (React Router numbers the entries in history.state.idx).
 */
const TRAIL = 'smartmaint.trail'

const readTrail = (): string[] => {
  try {
    return JSON.parse(sessionStorage.getItem(TRAIL) ?? '[]') as string[]
  } catch {
    return []
  }
}
const indexNow = () => Number((window.history.state as { idx?: number } | null)?.idx ?? 0)

/**
 * React Router calls every page opened by its address "default", so two of them in one tab would share what is kept.
 * Called before the router is made: gives such an entry a key of its own (a reload keeps it).
 */
export function nameFirstEntry() {
  const state = window.history.state as { key?: string } | null
  if (state?.key) return
  window.history.replaceState({ ...state, key: Math.random().toString(36).slice(2, 10) }, '')
}

/** Once in the app's layout: writes down each page as it is opened. */
export function useTrailKeeper() {
  const location = useLocation()
  const type = useNavigationType()
  useLayoutEffect(() => {
    const at = indexNow()
    const trail = readTrail()
    // A new page drops what was ahead, as the browser does.
    const kept = type === 'PUSH' ? trail.slice(0, at) : trail
    kept[at] = location.pathname + location.search
    save(TRAIL, kept)
  }, [location, type])
}

const pathOf = (url: string) => url.split('?')[0] ?? ''
/** Forms are left behind: going back to one would open it again. */
const isForm = (path: string) => /\/(new|edit|approve|draft)$/.test(path)

/** The page before this one, and how many steps back it is; null when this one was opened directly. */
export function usePreviousPage(): { url: string; steps: number } | null {
  const { pathname } = useLocation()
  const at = indexNow()
  const trail = readTrail()
  for (let i = at - 1; i >= 0; i--) {
    const url = trail[i]
    if (!url) return null
    if (pathOf(url) !== pathname && !isForm(pathOf(url))) return { url, steps: at - i }
  }
  return null
}

/**
 * useState whose value belongs to the history entry: a filter, a page or a week is as it was when the user comes back to
 * the list, and starts afresh when the list is opened from the menu. For plain values (kept as JSON).
 */
export function useKeptState<T>(
  name: string,
  initial: T | (() => T),
): [T, Dispatch<SetStateAction<T>>] {
  const { key, pathname } = useLocation()
  const place = `smartmaint.kept.${pathname}.${key}.${name}`
  const [value, setValue] = useState<T>(() => {
    try {
      const kept = sessionStorage.getItem(place)
      if (kept !== null) return JSON.parse(kept) as T
    } catch {
      // nothing usable is kept
    }
    return initial instanceof Function ? initial() : initial
  })
  useEffect(() => save(place, value), [place, value])
  return [value, setValue]
}

/** A full or blocked storage only costs the comfort, never the page. */
function save(key: string, value: unknown) {
  try {
    sessionStorage.setItem(key, JSON.stringify(value))
  } catch {
    // ignore
  }
}
