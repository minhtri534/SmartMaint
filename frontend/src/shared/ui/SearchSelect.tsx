import { useId, useState, type KeyboardEvent } from 'react'
import { cn } from '@/shared/utils/cn'
import { controlClass } from './control-class'
import { Field } from './Field'

export interface SearchSelectOption {
  value: string
  label: string
}

interface SearchSelectProps {
  label: string
  options: SearchSelectOption[]
  /** The chosen option's value ('' = none). */
  value: string
  onChange: (value: string) => void
  placeholder?: string
  error?: string
  hint?: string
  /** At most this many matches are listed; type more to narrow them. */
  limit?: number
}

/**
 * A select you can type into (meeting note 01/12: with hundreds of asset types a plain dropdown is too long). Typing
 * filters the options; click one, or use the arrow keys and Enter. The list opens under the field, inside the page or
 * dialog, so it never needs a floating layer.
 */
export function SearchSelect({
  label,
  options,
  value,
  onChange,
  placeholder = 'Type to search…',
  error,
  hint,
  limit = 50,
}: SearchSelectProps) {
  const id = useId()
  const listId = `${id}-list`
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState('')
  const [active, setActive] = useState(0)
  const selected = options.find((o) => o.value === value)
  const words = query.trim().toLowerCase()
  const matches = options.filter((o) => !words || o.label.toLowerCase().includes(words))
  const shown = matches.slice(0, limit)

  const choose = (option: SearchSelectOption) => {
    onChange(option.value)
    setOpen(false)
    setQuery('')
  }

  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault()
      setOpen(true)
      const step = e.key === 'ArrowDown' ? 1 : -1
      setActive((i) => (shown.length === 0 ? 0 : (i + step + shown.length) % shown.length))
    } else if (e.key === 'Enter' && open) {
      e.preventDefault()
      const option = shown[active]
      if (option) choose(option)
    } else if (e.key === 'Escape' && open) {
      e.preventDefault()
      setOpen(false)
      setQuery('')
    }
  }

  return (
    <Field id={id} label={label} error={error} hint={hint}>
      <input
        id={id}
        type="text"
        role="combobox"
        autoComplete="off"
        aria-expanded={open}
        aria-controls={listId}
        aria-autocomplete="list"
        aria-activedescendant={open && shown[active] ? `${listId}-${active}` : undefined}
        aria-invalid={error ? true : undefined}
        aria-describedby={error || hint ? `${id}-message` : undefined}
        placeholder={selected ? selected.label : placeholder}
        value={open ? query : (selected?.label ?? '')}
        onFocus={() => {
          setOpen(true)
          setQuery('')
          setActive(0)
        }}
        onChange={(e) => {
          setQuery(e.target.value)
          setActive(0)
          setOpen(true)
        }}
        // let a click on an option land before the list closes
        onBlur={() => setTimeout(() => setOpen(false), 120)}
        onKeyDown={onKeyDown}
        className={controlClass(error) + ' h-[38px]'}
      />
      {open && (
        <ul
          id={listId}
          role="listbox"
          aria-label={label}
          className="border-border rounded-control bg-surface -mt-1 max-h-56 overflow-y-auto overscroll-contain border py-1"
        >
          {shown.length === 0 ? (
            <li className="text-muted px-3 py-2 text-sm">No match for “{query}”.</li>
          ) : (
            shown.map((o, i) => (
              <li
                key={o.value}
                id={`${listId}-${i}`}
                role="option"
                aria-selected={o.value === value}
                onMouseDown={(e) => {
                  e.preventDefault()
                  choose(o)
                }}
                onMouseEnter={() => setActive(i)}
                className={cn(
                  'cursor-pointer px-3 py-2 text-sm',
                  i === active && 'bg-raised',
                  o.value === value && 'font-medium',
                )}
              >
                {o.label}
              </li>
            ))
          )}
          {matches.length > shown.length && (
            <li className="text-muted px-3 py-2 text-xs">
              {matches.length - shown.length} more: type more to narrow the list.
            </li>
          )}
        </ul>
      )}
    </Field>
  )
}
