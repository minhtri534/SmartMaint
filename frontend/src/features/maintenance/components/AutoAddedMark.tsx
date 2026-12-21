import { Icon } from '@/shared/ui'

/** Council 21/12 (comment 6): the asset joined the plan on its own when its setup request was approved. */
export function AutoAddedMark() {
  return (
    <span role="img" aria-label="Added automatically" title="Added automatically">
      <Icon name="auto" className="text-accent size-3.5" />
    </span>
  )
}
