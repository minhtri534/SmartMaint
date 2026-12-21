import { Link } from 'react-router'
import { assetDetailPath } from '@/app/paths'
import { TreeTile } from '@/features/facilities/components/TreeLook'
import { assetTypeIcon } from '@/features/maintenance/look'
import { EmptyBlock, Icon } from '@/shared/ui'
import type { Failures } from '../types'
import { KpiPill } from './KpiPill'

/**
 * The assets that fail most (council 21/12): the name, then pills for repairs (all / last 30 days), the mean days
 * between failures, and a shield when still under warranty. The place is in the tooltip. Long lists end in "+N more".
 */
export function ProblemAssets({
  assets,
  limit,
  moreTo,
}: {
  assets: Failures['problemAssets']
  limit?: number
  /** Where "+N more" leads (the full list). */
  moreTo?: string
}) {
  if (assets.length === 0) return <EmptyBlock>No asset was repaired.</EmptyBlock>
  const shown = limit ? assets.slice(0, limit) : assets
  const more = assets.length - shown.length
  return (
    <ul className="flex flex-col">
      {shown.map((a) => (
        <li
          key={a.id}
          className="border-rule flex items-center gap-3 border-b py-2.5 first:pt-0 last:border-0 last:pb-0"
        >
          <TreeTile icon={assetTypeIcon(a.typeName)} />
          <Link
            to={assetDetailPath(a.id)}
            title={`${a.typeName} · ${a.location}`}
            className="min-w-0 flex-1 truncate text-sm font-semibold underline-offset-2 hover:underline"
          >
            {a.name}
          </Link>
          <span className="flex flex-none flex-wrap items-center justify-end gap-1.5">
            <KpiPill
              icon="wrench"
              value={a.repairs}
              tone={a.repairsLast30Days >= 3 ? 'alert' : 'neutral'}
              label={`${a.repairs} repairs in the period, ${a.repairsLast30Days} in the last 30 days`}
            />
            {a.mtbfDays != null && (
              <KpiPill
                icon="clock"
                value={`~${Math.round(a.mtbfDays)} d`}
                label={`Fails every ${a.mtbfDays} days on average (MTBF)`}
              />
            )}
            {a.underWarranty && <KpiPill icon="shield" value="" tone="ok" label="Under warranty" />}
          </span>
        </li>
      ))}
      {more > 0 && (
        <li className="pt-2.5 text-xs">
          {moreTo ? (
            <Link
              to={moreTo}
              className="text-muted hover:text-ink flex items-center gap-1 font-medium tabular-nums"
            >
              +{more} more <Icon name="arrowRight" className="size-3.5" />
            </Link>
          ) : (
            <span className="text-muted">+{more} more</span>
          )}
        </li>
      )}
    </ul>
  )
}
