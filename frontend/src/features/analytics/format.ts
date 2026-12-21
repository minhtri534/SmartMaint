import { formatDuration } from '@/shared/utils/format'

/** 0.873 → "87%"; empty → "—". */
export const percent = (rate: number | null) => (rate === null ? '—' : `${Math.round(rate * 100)}%`)

export const minutes = (value: number | null) =>
  value === null ? '—' : formatDuration(value * 60_000)

export const hours = (value: number | null) =>
  value === null ? '—' : formatDuration(value * 3_600_000)

/** 12_400_000 → "12.4M", 412_000 → "412k" (whole VND, short for a tile); empty → "—". */
export function compactVnd(value: number | null | undefined) {
  if (value === null || value === undefined) return '—'
  const short = (n: number, unit: string) => `${Number(n.toFixed(n < 10 ? 1 : 0))}${unit}`
  if (value >= 1e9) return short(value / 1e9, 'B')
  if (value >= 1e6) return short(value / 1e6, 'M')
  if (value >= 1e3) return short(value / 1e3, 'k')
  return String(Math.round(value))
}
