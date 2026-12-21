import type { Role } from '@/shared/types/role'
import type { IconName } from '@/shared/ui'

/** One icon per role (council 21/12, look E): shown beside the role instead of a line of text. */
export const ROLE_ICONS: Record<Role, IconName> = {
  customer: 'home',
  staff: 'building',
  technician: 'wrench',
  manager: 'chart',
  admin: 'shield',
}
