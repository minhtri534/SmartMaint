import { useId, useState } from 'react'
import { cn } from '@/shared/utils/cn'

interface PhotoPickerProps {
  label: string
  value: string[]
  onChange: (photos: string[]) => void
  max?: number
  error?: string
  hint?: string
  /** Shown under each photo. */
  captions?: string[]
  /** The picked photos go here first (e.g. to a confirm step) instead of straight into the value. */
  onPicked?: (photos: string[]) => void
  /** Photos already saved, shown first with their own remove button; they count toward max. */
  saved?: { id: number; url: string; caption: string | null }[]
  onRemoveSaved?: (id: number) => void
  /** The longest side kept, in px: a floor plan needs more than a photo to stay readable. */
  maxSide?: number
}

/**
 * Pick photos from the device and preview them. Photos are shrunk to JPEG data URLs of at most maxSide px.
 * TODO(api): upload to Supabase Storage through the Attachment module and keep the returned ids instead.
 */
export function PhotoPicker({
  label,
  value,
  onChange,
  max = 5,
  error,
  hint,
  captions,
  onPicked,
  saved = [],
  onRemoveSaved,
  maxSide = 960,
}: PhotoPickerProps) {
  const inputId = useId()
  const [reading, setReading] = useState(false)

  async function onFiles(files: FileList | null) {
    if (!files) return
    setReading(true)
    try {
      const room = max - saved.length - value.length
      const picked = Array.from(files)
        .filter((f) => f.type.startsWith('image/'))
        .slice(0, room)
      const urls = await Promise.all(picked.map((f) => shrinkToDataUrl(f, maxSide)))
      if (onPicked) onPicked(urls)
      else onChange([...value, ...urls])
    } finally {
      setReading(false)
    }
  }

  return (
    <div className="flex flex-col gap-1.5">
      <span className="text-sm font-medium">{label}</span>
      <div className="flex flex-wrap gap-2">
        {saved.map((p) => (
          <div key={p.id} className="relative w-20">
            <img
              src={p.url}
              alt={p.caption ?? 'A saved photo'}
              className="border-border size-20 rounded-lg border object-cover"
            />
            {p.caption && <p className="text-muted mt-1 line-clamp-2 text-xs">{p.caption}</p>}
            <button
              type="button"
              onClick={() => onRemoveSaved?.(p.id)}
              className="bg-primary text-on-primary absolute -top-2 -right-2 grid size-5 place-items-center rounded-full text-xs"
              aria-label="Remove saved photo"
            >
              ×
            </button>
          </div>
        ))}
        {value.map((url, i) => (
          <div key={url.slice(-40) + i} className="relative w-20">
            <img
              src={url}
              alt={captions?.[i] ?? ''}
              className="border-border size-20 rounded-lg border object-cover"
            />
            {captions?.[i] && <p className="text-muted mt-1 line-clamp-2 text-xs">{captions[i]}</p>}
            <button
              type="button"
              onClick={() => onChange(value.filter((_, j) => j !== i))}
              className="bg-primary text-on-primary absolute -top-2 -right-2 grid size-5 place-items-center rounded-full text-xs"
              aria-label="Remove photo"
            >
              ×
            </button>
          </div>
        ))}
        {saved.length + value.length < max && (
          <label
            htmlFor={inputId}
            className={cn(
              'text-muted hover:bg-raised flex size-20 cursor-pointer flex-col items-center justify-center',
              'rounded-lg border border-dashed text-xs',
              error ? 'border-negative' : 'border-control',
            )}
          >
            <span className="text-xl leading-none">+</span>
            {reading ? 'Reading…' : 'Add photo'}
          </label>
        )}
        <input
          id={inputId}
          type="file"
          accept="image/*"
          multiple
          className="sr-only"
          onChange={(e) => {
            void onFiles(e.target.files)
            e.target.value = ''
          }}
        />
      </div>
      {(error || hint) && (
        <p className={cn('text-xs', error ? 'text-negative' : 'text-muted')}>{error ?? hint}</p>
      )}
    </div>
  )
}

async function shrinkToDataUrl(file: File, maxSide: number): Promise<string> {
  const bitmap = await createImageBitmap(file)
  const scale = Math.min(1, maxSide / Math.max(bitmap.width, bitmap.height))
  const canvas = document.createElement('canvas')
  canvas.width = Math.round(bitmap.width * scale)
  canvas.height = Math.round(bitmap.height * scale)
  const context = canvas.getContext('2d')
  if (context) {
    // JPEG has no transparency: a plan saved as a transparent PNG would turn black.
    context.fillStyle = '#fff'
    context.fillRect(0, 0, canvas.width, canvas.height)
  }
  context?.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
  bitmap.close()
  return canvas.toDataURL('image/jpeg', 0.8)
}
