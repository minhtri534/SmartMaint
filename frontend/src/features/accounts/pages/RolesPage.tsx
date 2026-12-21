import { ROLE_LABELS, ROLES, type Role } from '@/shared/types/role'
import { Badge, Card, Icon, PageHeader } from '@/shared/ui'
import { ROLE_ICONS } from '../role-icon'

/**
 * What each role does and sees (SRS role matrix, Leader decisions 12/10 and 28/10), as short tags (council 21/12,
 * look E: fewer words).
 */
const ROLE_SCOPE: Record<Role, { does: string[]; sees: string }> = {
  customer: {
    does: ['Report', 'Follow', 'Cancel', 'Rate'],
    sees: 'Own requests, any building',
  },
  staff: {
    does: ['Review', 'Assign', 'Verify', 'Close'],
    sees: 'Assigned buildings',
  },
  technician: {
    does: ['Accept', 'Decline', 'Repair', 'Complete'],
    sees: 'Assigned work',
  },
  manager: {
    does: ['Approve plans', 'Approve setup', 'Statistics'],
    sees: 'Assigned buildings, read only',
  },
  admin: {
    does: ['Accounts', 'SLA', 'Catalog', 'Audit log'],
    sees: 'No case content',
  },
}

/** ADM-05 Roles and permissions (reference). The five roles are fixed in code; this page only explains them. */
export function RolesPage() {
  return (
    <div className="flex max-w-[860px] flex-col gap-5">
      <PageHeader title="Roles" />
      <Card padding="none">
        <ul className="flex flex-col">
          {ROLES.map((r) => (
            <li
              key={r}
              className="border-rule flex flex-wrap items-center gap-x-4 gap-y-2 border-b px-5 py-4 last:border-0"
            >
              <span className="flex w-60 flex-none items-center gap-3 font-medium">
                <Icon name={ROLE_ICONS[r]} className="text-muted size-5" />
                {ROLE_LABELS[r]}
              </span>
              <span className="flex min-w-0 flex-1 flex-wrap items-center gap-1.5">
                {ROLE_SCOPE[r].does.map((d) => (
                  <Badge key={d} tone="accent">
                    {d}
                  </Badge>
                ))}
              </span>
              <span title="Sees" className="text-muted flex items-center gap-1.5 text-xs">
                <Icon name="search" className="size-3.5" />
                <span className="sr-only">Sees:</span>
                {ROLE_SCOPE[r].sees}
              </span>
            </li>
          ))}
        </ul>
      </Card>
    </div>
  )
}
