import { TreeDot } from '@/features/facilities'
import { Badge, Icon } from '@/shared/ui'
import type { Role } from '@/shared/types/role'
import { ROLE_LABELS } from '@/shared/types/role'
import { ROLE_ICONS } from '../role-icon'
import type { AccountSummary } from '../types'

/**
 * One mark per row (U4): Locked wins over Deactivated wins over Active. Council 21/12 (look E): active is only a green
 * dot unless `words` asks for the word too.
 */
export function AccountStatusBadge({
  account,
  words = false,
}: {
  account: Pick<AccountSummary, 'status' | 'isLocked'>
  words?: boolean
}) {
  if (account.isLocked) return <Badge tone="warning">Locked</Badge>
  if (account.status === 'deactivated') return <Badge>Deactivated</Badge>
  return words ? <Badge tone="positive">Active</Badge> : <TreeDot tone="ok" label="Active" />
}

/** The role as its icon and name. */
export function RoleMark({ role }: { role: Role }) {
  return (
    <span className="flex items-center gap-2">
      <Icon name={ROLE_ICONS[role]} className="text-muted" />
      {ROLE_LABELS[role]}
    </span>
  )
}
