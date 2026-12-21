import { Icon, type IconName } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'

/** A row action as an icon button (council 21/12, look E): the words live in aria-label and the tooltip. */
export function IconAction({
  icon,
  label,
  onClick,
  danger,
  disabled,
}: {
  icon: IconName
  label: string
  onClick: () => void
  danger?: boolean
  disabled?: boolean
}) {
  return (
    <button
      type="button"
      aria-label={label}
      title={label}
      onClick={onClick}
      disabled={disabled}
      className={cn(
        'text-muted hover:bg-active flex size-10 flex-none items-center justify-center rounded-lg disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-transparent',
        danger ? 'hover:text-negative' : 'hover:text-ink',
      )}
    >
      <Icon name={icon} className="size-4.5" />
    </button>
  )
}
