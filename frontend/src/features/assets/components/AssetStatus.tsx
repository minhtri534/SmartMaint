import { TreeDot } from '@/features/facilities'
import { Badge } from '@/shared/ui'
import type { AssetSummary } from '../types'

/**
 * One mark per asset (U4; council 21/12, look E): retired > open cases > in service. In service is only a green dot,
 * open cases a red dot and their number.
 */
export function AssetStatus({ a }: { a: Pick<AssetSummary, 'retiredAt' | 'openCases'> }) {
  if (a.retiredAt) return <Badge>Retired</Badge>
  if (a.openCases > 0) {
    const label = a.openCases === 1 ? '1 open case' : `${a.openCases} open cases`
    return (
      <span
        title={label}
        className="bg-pill-negative-bg text-pill-negative-ink inline-flex h-6 flex-none items-center gap-1.5 rounded-full px-2 text-xs font-semibold tabular-nums"
      >
        <span className="bg-negative size-2 rounded-full" />
        {a.openCases}
        <span className="sr-only">{label}</span>
      </span>
    )
  }
  return <TreeDot tone="ok" label="In service" />
}
