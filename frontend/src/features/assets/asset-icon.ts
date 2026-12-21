import type { IconName } from '@/shared/ui'

/**
 * A type's icon from its category and name (council 21/12, look E); anything else is a box. Same rule as the building
 * tree of the setup requests.
 */
export function assetIcon(text: string): IconName {
  const t = text.toLowerCase()
  if (/lift|elevator/.test(t)) return 'lift'
  if (/light|lamp|led/.test(t)) return 'bulb'
  if (/fire|smoke|extinguish/.test(t)) return 'flame'
  if (/cctv|camera/.test(t)) return 'camera'
  if (/door|lock|access|turnstile/.test(t)) return 'key'
  if (/air|hvac|cool|condition|ventil/.test(t)) return 'snow'
  if (/water|plumb|heater|basin|toilet|sanitary/.test(t)) return 'drop'
  if (/electr|power|board|generator/.test(t)) return 'bolt'
  return 'box'
}
