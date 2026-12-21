import type { IconName } from '@/shared/ui'
import type { Urgency } from './types'

/** An asset type's icon from its name (council 21/12: icons instead of words); anything else is a box. */
export function assetTypeIcon(text: string): IconName {
  const t = text.toLowerCase()
  if (/lift|elevator/.test(t)) return 'lift'
  if (/light|lamp|led/.test(t)) return 'bulb'
  if (/fire|smoke|extinguish/.test(t)) return 'flame'
  if (/cctv|camera/.test(t)) return 'camera'
  if (/door|lock|access|turnstile/.test(t)) return 'key'
  if (/air|hvac|cool|condition|ventil/.test(t)) return 'snow'
  if (/water|plumb|heater|basin|toilet|sanitary|pump/.test(t)) return 'drop'
  if (/electr|power|board|generator/.test(t)) return 'bolt'
  return 'box'
}

/** Only the urgent levels get a coloured badge; normal and low stay quiet. */
export const URGENCY_TONE: Record<Urgency, 'negative' | 'warning' | null> = {
  emergency: 'negative',
  high: 'warning',
  normal: null,
  low: null,
}
