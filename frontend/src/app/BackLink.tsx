import type { MouseEvent } from 'react'
import { Link, matchPath, useNavigate } from 'react-router'
import { Icon } from '@/shared/ui'
import { usePreviousPage } from '@/shared/utils/trail'
import { NAV_ITEMS } from './navigation'
import { paths } from './paths'

/** Pages opened from another page: how a link back to them reads. The menu's pages use their menu label. */
const DETAIL_LABELS: readonly [string, string][] = [
  [paths.caseDetail, 'Case'],
  [paths.assetDetail, 'Asset'],
  [paths.assetChangeDetail, 'Setup request'],
  [paths.planTrigger, 'Trigger'],
  [paths.planDetail, 'Maintenance plan'],
  [paths.accountDetail, 'Account'],
]

const labelOf = (url: string) => {
  const path = url.split('?')[0] ?? ''
  return (
    NAV_ITEMS.find((i) => i.to === path)?.label ??
    DETAIL_LABELS.find(([pattern]) => matchPath(pattern, path))?.[1]
  )
}

/**
 * The link above a page's title (team note 23/12): back to the page the user came from, as they left it (the calendar's
 * week, a list's filters). Opened directly (a notification link, a QR label), it goes to the page's usual parent.
 */
export function BackLink({ to, label }: { to: string; label: string }) {
  const navigate = useNavigate()
  const previous = usePreviousPage()
  const previousLabel = previous && labelOf(previous.url)
  const back = (e: MouseEvent) => {
    if (!previousLabel || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return
    e.preventDefault()
    void navigate(-previous.steps)
  }
  return (
    <Link
      to={previousLabel ? previous.url : to}
      onClick={back}
      className="hover:text-ink inline-flex min-h-8 items-center gap-1"
    >
      <Icon name="back" className="size-3.5" />
      {previousLabel || label}
    </Link>
  )
}
