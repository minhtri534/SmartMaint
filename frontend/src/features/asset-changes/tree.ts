import type { BuildingNode } from '@/features/facilities'
import {
  ROOM_KIND_LABELS,
  type ChangeItemRequest,
  type ChangePlace,
  type RoomAsset,
  type RoomKind,
} from './types'

/**
 * The building tree with a change list laid over it (meeting note 18/11, tree version 24/11). Pure functions, so the
 * staff editor and the manager's review show the same thing.
 *
 * A place is named by a "ref": "b12" / "f3" / "r7" / "a9" for one that exists, or the key of the line that adds it
 * ("n4"). Deleted or moved things stay where they are and are only marked; every level above a change gets a dot.
 */

/** A line of the list on the client: the request, plus what the server said about it. */
export type Line = ChangeItemRequest & {
  at?: ChangePlace | null
  problem?: string | null
  targetLabel?: string | null
  /** As saved, for the pages without the option lists. */
  typeName?: string | null
  manufacturerName?: string | null
  /** The signed URL of the line's saved photo (sent by the server, never sent back). */
  photoUrl?: string | null
}

export type Mark = 'new' | 'edited' | 'deleted' | 'moving-out' | 'moving-in' | null

export interface Row {
  ref: string
  /** The existing building / floor / room / asset id; null for a new one. */
  id: number | null
  name: string
  sub: string | null
  mark: Mark
  /** The line that marks it (the one Undo removes). */
  line: Line | null
  /** Something below it changes. */
  dirty: boolean
  /** "Moving to …" / "Moving here from …". */
  note: string | null
  problem: string | null
  // Council 21/12: icons and numbers instead of a line of text.
  stats?: Stat[]
  kind?: RoomKind
  /** A case is still open in it (or below it). */
  alert?: boolean
  typeId?: number | null
  /** More than 1 = a lot. */
  quantity?: number
  /** A room's m². */
  areaM2?: number | null
}

export interface Stat {
  icon: 'layers' | 'door' | 'box' | 'swap'
  value: number
  label: string
}

/** B2, B1, G, 1, 2… (as the server orders them), other names last. */
const floorOrder = (number: string) => {
  const n = number.trim().toUpperCase()
  if (/^B\d+$/.test(n)) return -Number(n.slice(1))
  if (n === 'G') return 0
  return /^\d+$/.test(n) ? Number(n) : 1000
}
const natural = (x: string, y: string) => x.localeCompare(y, undefined, { numeric: true })
const numberOf = (row: Row) => row.name.replace(/^Floor /, '')

const count = (rooms: { assetCount: number }[]) => rooms.reduce((n, r) => n + r.assetCount, 0)
const roomsIn = (b: BuildingNode) => b.floors.flatMap((f) => f.rooms)
const anyOpen = (rooms: { openCases?: number }[]) => rooms.some((r) => (r.openCases ?? 0) > 0)

const isNew = (ref: string) => ref.startsWith('n')
const idOf = (ref: string) => Number(ref.slice(1))

/** Where a new or moved floor / room / asset goes: its existing parent, or the line that adds the parent. */
export function parentRef(l: Line): string | null {
  switch (l.kind) {
    case 'add_floor':
      return l.buildingId ? `b${l.buildingId}` : l.parentKey
    case 'add_room':
      return l.floorId ? `f${l.floorId}` : l.parentKey
    case 'add_asset':
    case 'edit_asset':
      return l.roomId ? `r${l.roomId}` : l.parentKey
    default:
      return null
  }
}

/** Parents of the existing places, from the facility tree. */
export function indexTree(tree: BuildingNode[]) {
  const parent = new Map<string, string>()
  const label = new Map<string, string>()
  for (const b of tree) {
    label.set(`b${b.id}`, b.name)
    for (const f of b.floors) {
      parent.set(`f${f.id}`, `b${b.id}`)
      label.set(`f${f.id}`, f.name)
      for (const r of f.rooms) {
        parent.set(`r${r.id}`, `f${f.id}`)
        label.set(`r${r.id}`, r.roomNumber)
      }
    }
  }
  return { parent, label }
}
export type TreeIndex = ReturnType<typeof indexTree>

/** Every ref above (and including) a place, following new places through their lines. */
export function chain(ref: string | null, lines: Line[], index: TreeIndex): string[] {
  const refs: string[] = []
  let current = ref
  while (current && !refs.includes(current)) {
    refs.push(current)
    if (isNew(current)) {
      const line = lines.find((l) => l.key === current)
      current = line ? parentRef(line) : null
    } else {
      current = index.parent.get(current) ?? null
    }
  }
  return refs
}

/** The refs that have a change at or below them, with the keys of the lines that make it. */
export function changesAt(lines: Line[], index: TreeIndex): Map<string, Set<string>> {
  const changes = new Map<string, Set<string>>()
  for (const l of lines) {
    const mark = (ref: string) => {
      const keys = changes.get(ref)
      if (keys) keys.add(l.key)
      else changes.set(ref, new Set([l.key]))
    }
    const markUp = (ref: string | null) => chain(ref, lines, index).forEach(mark)
    if (l.kind === 'add_building') markUp(l.key)
    markUp(parentRef(l))
    if (l.buildingId) markUp(`b${l.buildingId}`)
    if (l.floorId) markUp(`f${l.floorId}`)
    if (l.roomId) markUp(`r${l.roomId}`)
    if (l.assetId) mark(`a${l.assetId}`)
    if (l.at) {
      mark(`b${l.at.buildingId}`)
      if (l.at.floorId) mark(`f${l.at.floorId}`)
      if (l.at.roomId) mark(`r${l.at.roomId}`)
    }
  }
  return changes
}

/** The refs that have a change at or below them. */
export const dirtyRefs = (lines: Line[], index: TreeIndex) =>
  new Set(changesAt(lines, index).keys())

/**
 * An approved list as it was sent: the places it made are new again, and leave the tree it is laid over. What it
 * deleted is no longer in the tree (see isPlaced).
 */
export function beforeApproval(
  tree: BuildingNode[],
  lines: Line[],
): { tree: BuildingNode[]; lines: Line[] } {
  const made = new Map<string, string>()
  for (const l of lines) {
    if (l.kind === 'add_building' && l.buildingId) made.set(`b${l.buildingId}`, l.key)
    if (l.kind === 'add_floor' && l.floorId) made.set(`f${l.floorId}`, l.key)
    if (l.kind === 'add_room' && l.roomId) made.set(`r${l.roomId}`, l.key)
  }
  const asSent = (l: Line): Line => {
    const own: Partial<Line> =
      l.kind === 'add_building'
        ? { buildingId: null }
        : l.kind === 'add_floor'
          ? { floorId: null }
          : l.kind === 'add_room'
            ? { roomId: null }
            : {}
    const parent = made.get(parentRef(l) ?? '')
    return {
      ...l,
      ...own,
      ...(parent && { buildingId: null, floorId: null, roomId: null, parentKey: parent }),
      at: l.kind.startsWith('add_') || made.has(`r${l.at?.roomId}`) ? null : l.at,
    }
  }
  return {
    tree: tree
      .filter((b) => !made.has(`b${b.id}`))
      .map((b) => ({
        ...b,
        floors: b.floors
          .filter((f) => !made.has(`f${f.id}`))
          .map((f) => ({ ...f, rooms: f.rooms.filter((r) => !made.has(`r${r.id}`)) })),
      })),
    lines: lines.map(asSent),
  }
}

/** Does the tree have a place to show the line? Not when its target (or where it goes) is gone. */
export function isPlaced(l: Line, lines: Line[], index: TreeIndex): boolean {
  const inTree = (ref: string | null) => {
    const top = chain(ref, lines, index).at(-1)
    return (
      top !== undefined &&
      (index.label.has(top)
        ? top.startsWith('b')
        : lines.some((x) => x.kind === 'add_building' && x.key === top))
    )
  }
  switch (l.kind) {
    case 'add_building':
      return true
    case 'edit_building':
    case 'delete_building':
      return inTree(`b${l.buildingId}`)
    case 'rename_floor':
    case 'delete_floor':
      return inTree(`f${l.floorId}`)
    case 'rename_room':
    case 'delete_room':
      return inTree(`r${l.roomId}`)
    case 'edit_asset':
    case 'retire_asset':
    case 'delete_asset':
      return inTree(l.at?.roomId ? `r${l.at.roomId}` : null) || inTree(parentRef(l))
    default:
      return inTree(parentRef(l))
  }
}

/** The name an edited or deleted thing had when the line was written, from the line's label. */
export function nameBefore(l: Line): string | null {
  if (!l.targetLabel || l.kind.startsWith('add_')) return null
  return l.assetId
    ? l.targetLabel.replace(/ \([^(]*\)$/, '')
    : l.kind === 'edit_building' || l.kind === 'delete_building'
      ? l.targetLabel
      : (l.targetLabel.split(' · ').at(-1) ?? null)
}

/** The existing assets of a room that the list changes, from the lines alone (the room itself is not read). */
export function changedAssets(roomRef: string, lines: Line[]): RoomAsset[] {
  return lines
    .filter((l) => l.assetId && l.kind !== 'add_asset' && `r${l.at?.roomId}` === roomRef)
    .map((l) => ({
      id: l.assetId!,
      name: nameBefore(l) ?? l.name ?? '',
      typeId: l.typeId ?? 0,
      typeName: l.typeName ?? '',
      categoryName: '',
      manufacturerName: null,
      hasCopyright: false,
      warrantyEndDate: null,
      openCases: 0,
      tracking: 'item',
      quantity: l.quantity ?? 1,
      info: null,
    }))
}

/** "Tower A · Floor 5 · 503" for a room (existing or new). */
export function placeLabel(ref: string | null, lines: Line[], index: TreeIndex): string {
  return chain(ref, lines, index)
    .reverse()
    .map((r) => {
      if (!isNew(r)) return index.label.get(r) ?? '?'
      const l = lines.find((x) => x.key === r)
      return l?.kind === 'add_floor' ? `Floor ${l.name}` : (l?.name ?? '?')
    })
    .join(' · ')
}

const markOf = (line: Line | undefined, deleteKinds: string[]): Mark =>
  !line ? null : deleteKinds.includes(line.kind) ? 'deleted' : 'edited'

/** The buildings: those that exist, then the new ones. */
export function buildingRows(tree: BuildingNode[], lines: Line[], dirty: Set<string>): Row[] {
  const existing = tree.map((b): Row => {
    const line = lines.find(
      (l) => (l.kind === 'edit_building' || l.kind === 'delete_building') && l.buildingId === b.id,
    )
    const edited = line?.kind === 'edit_building'
    return {
      ref: `b${b.id}`,
      id: b.id,
      name: edited ? line.name! : b.name,
      sub: (edited ? line.address : b.address) ?? 'No address',
      mark: markOf(line, ['delete_building']),
      line: line ?? null,
      dirty: dirty.has(`b${b.id}`),
      note: null,
      problem: line?.problem ?? null,
      stats: [
        { icon: 'layers', value: b.floors.length, label: 'Floors' },
        { icon: 'door', value: roomsIn(b).length, label: 'Rooms' },
        { icon: 'box', value: count(roomsIn(b)), label: 'Assets' },
      ],
      alert: anyOpen(roomsIn(b)),
    }
  })
  const added = lines
    .filter((l) => l.kind === 'add_building')
    .map((l): Row => ({
      ...newRow(l, l.name ?? '', l.address ?? 'No address', dirty),
      stats: [{ icon: 'layers', value: newIn(lines, 'add_floor', l.key), label: 'Floors' }],
    }))
  return [...existing, ...added]
}

/** How many new things of a kind the list puts in a place. */
const newIn = (lines: Line[], kind: Line['kind'], ref: string) =>
  lines.filter((l) => l.kind === kind && parentRef(l) === ref).length

function newRow(l: Line, name: string, sub: string | null, dirty: Set<string>): Row {
  return {
    ref: l.key,
    id: null,
    name,
    sub,
    mark: 'new',
    line: l,
    dirty: dirty.has(l.key),
    note: null,
    problem: l.problem ?? null,
  }
}

/** The floors of a building (existing or new). */
export function floorRows(
  tree: BuildingNode[],
  buildingRef: string,
  lines: Line[],
  dirty: Set<string>,
): Row[] {
  const building = isNew(buildingRef) ? null : tree.find((b) => b.id === idOf(buildingRef))
  const existing = (building?.floors ?? []).map((f): Row => {
    const line = lines.find(
      (l) => (l.kind === 'rename_floor' || l.kind === 'delete_floor') && l.floorId === f.id,
    )
    return {
      ref: `f${f.id}`,
      id: f.id,
      name: line?.kind === 'rename_floor' ? `Floor ${line.name}` : f.name,
      sub: `${f.rooms.length} ${f.rooms.length === 1 ? 'room' : 'rooms'}`,
      mark: markOf(line, ['delete_floor']),
      line: line ?? null,
      dirty: dirty.has(`f${f.id}`),
      note: null,
      problem: line?.problem ?? null,
      stats: [
        { icon: 'door', value: f.rooms.length, label: 'Rooms' },
        { icon: 'box', value: count(f.rooms), label: 'Assets' },
      ],
      alert: anyOpen(f.rooms),
    }
  })
  const added = lines
    .filter((l) => l.kind === 'add_floor' && parentRef(l) === buildingRef)
    .map((l) => ({
      ...newRow(l, `Floor ${l.name ?? ''}`, null, dirty),
      stats: [{ icon: 'door' as const, value: newIn(lines, 'add_room', l.key), label: 'Rooms' }],
    }))
  return [...existing, ...added].sort(
    (x, y) =>
      floorOrder(numberOf(x)) - floorOrder(numberOf(y)) || natural(numberOf(x), numberOf(y)),
  )
}

/** The rooms of a floor (existing or new). */
export function roomRows(
  tree: BuildingNode[],
  floorRef: string,
  lines: Line[],
  dirty: Set<string>,
): Row[] {
  const floor = isNew(floorRef)
    ? null
    : tree.flatMap((b) => b.floors).find((f) => f.id === idOf(floorRef))
  const existing = (floor?.rooms ?? []).map((r): Row => {
    const line = lines.find(
      (l) => (l.kind === 'rename_room' || l.kind === 'delete_room') && l.roomId === r.id,
    )
    return {
      ref: `r${r.id}`,
      id: r.id,
      name: line?.kind === 'rename_room' ? line.name! : r.roomNumber,
      sub: roomSub(r.assetCount, (line?.kind === 'rename_room' && line.roomKind) || r.kind),
      kind: (line?.kind === 'rename_room' && line.roomKind) || r.kind,
      areaM2: line?.kind === 'rename_room' ? (line.areaM2 ?? null) : r.areaM2,
      stats: [{ icon: 'box', value: r.assetCount, label: 'Assets' }],
      alert: (r.openCases ?? 0) > 0,
      mark: markOf(line, ['delete_room']),
      line: line ?? null,
      dirty: dirty.has(`r${r.id}`),
      note: null,
      problem: line?.problem ?? null,
    }
  })
  const added = lines
    .filter((l) => l.kind === 'add_room' && parentRef(l) === floorRef)
    .map((l) => ({
      ...newRow(l, l.name ?? '', ROOM_KIND_LABELS[l.roomKind ?? 'leased'], dirty),
      kind: l.roomKind ?? 'leased',
      areaM2: l.areaM2 ?? null,
      stats: [{ icon: 'box' as const, value: newIn(lines, 'add_asset', l.key), label: 'Assets' }],
    }))
  return [...existing, ...added].sort((x, y) => natural(x.name, y.name))
}

/** "3 assets · Common area": the kind is shown for every room, so lobbies and technical rooms stand out. */
function roomSub(count: number, kind: RoomKind | undefined) {
  return `${count} ${count === 1 ? 'asset' : 'assets'} · ${ROOM_KIND_LABELS[kind ?? 'leased']}`
}

/**
 * The assets of a room: those in it now (an edit, a move out or a delete only marks them), the new ones, and the ones
 * the list moves in from another room.
 */
export function assetRows(
  roomRef: string,
  roomAssets: RoomAsset[],
  lines: Line[],
  index: TreeIndex,
): Row[] {
  const existing = roomAssets.map((a): Row => {
    const line = lines.find(
      (l) =>
        (l.kind === 'edit_asset' || l.kind === 'retire_asset' || l.kind === 'delete_asset') &&
        l.assetId === a.id,
    )
    const movesTo = line?.kind === 'edit_asset' ? parentRef(line) : null
    const moving = movesTo !== null && movesTo !== roomRef
    return {
      ref: `a${a.id}`,
      id: a.id,
      name: line?.kind === 'edit_asset' ? line.name! : a.name,
      sub: [a.typeName, a.manufacturerName, a.quantity > 1 ? `×${a.quantity}` : null]
        .filter(Boolean)
        .join(' · '),
      mark: moving ? 'moving-out' : markOf(line, ['retire_asset', 'delete_asset']),
      line: line ?? null,
      dirty: false,
      note: moving ? `Moving to ${placeLabel(movesTo, lines, index)}` : null,
      problem: line?.problem ?? null,
      typeId: line?.kind === 'edit_asset' ? line.typeId : a.typeId,
      quantity: line?.kind === 'edit_asset' ? (line.quantity ?? a.quantity) : a.quantity,
      alert: a.openCases > 0,
    }
  })
  const here = new Set(roomAssets.map((a) => a.id))
  const added = lines
    .filter(
      (l) =>
        parentRef(l) === roomRef &&
        (l.kind === 'add_asset' || (l.kind === 'edit_asset' && !here.has(l.assetId ?? 0))),
    )
    .map((l): Row => ({
      ref: l.kind === 'add_asset' ? l.key : `a${l.assetId}`,
      id: l.assetId,
      name: l.name ?? '',
      sub: null,
      mark: l.kind === 'add_asset' ? 'new' : 'moving-in',
      line: l,
      dirty: false,
      note:
        l.kind === 'edit_asset' && l.at?.roomId
          ? `Moving here from ${placeLabel(`r${l.at.roomId}`, lines, index)}`
          : null,
      problem: l.problem ?? null,
      typeId: l.typeId,
      quantity: l.quantity ?? 1,
    }))
  return [...existing, ...added]
}

/** B2, B1, G, 1…9 for 2 basements and 10 floors above ground (the ground floor is one of them). */
export function floorNames(basements: number, floors: number): string[] {
  return [
    ...Array.from({ length: basements }, (_, i) => `B${basements - i}`),
    ...Array.from({ length: floors }, (_, i) => (i === 0 ? 'G' : String(i))),
  ]
}

/** The next free room numbers of a floor: 501, 502… on 5, G01… on G, B1-01… on B1. */
export function roomNames(floor: string, rooms: number, taken: string[]): string[] {
  const prefix = /^(\d+|G)$/i.test(floor) ? floor : `${floor}-`
  const used = new Set(taken.map((t) => t.trim().toLowerCase()))
  const names: string[] = []
  for (let i = 1; names.length < rooms; i++) {
    const name = `${prefix}${String(i).padStart(2, '0')}`
    if (!used.has(name.toLowerCase())) names.push(name)
  }
  return names
}

/** "501 – 512" for a run of names, all of them when there are few. */
export const namesInShort = (names: string[]) =>
  names.length <= 6 ? names.join(', ') : `${names.slice(0, 3).join(', ')} … ${names.at(-1)}`

/** The most lines one request may hold (mirrors backend ChangeListRequestValidator). */
export const MAX_LINES = 1000

/** The next free line key ("n7"). */
export function nextKey(lines: Line[]): string {
  return `n${Math.max(0, ...lines.map((l) => Number(l.key.slice(1)) || 0)) + 1}`
}

/** Removes a line and every line that builds on it (a new floor's rooms, their assets…). */
export function withoutLine(lines: Line[], key: string): Line[] {
  const gone = new Set([key])
  let grew = true
  while (grew) {
    grew = false
    for (const l of lines) {
      const parent = l.parentKey
      if (parent && gone.has(parent) && !gone.has(l.key)) {
        gone.add(l.key)
        grew = true
      }
    }
  }
  return lines.filter((l) => !gone.has(l.key))
}

/** An empty line of a kind, to fill in. */
export function emptyLine(kind: Line['kind'], key: string): Line {
  return {
    kind,
    key,
    parentKey: null,
    buildingId: null,
    floorId: null,
    roomId: null,
    assetId: null,
    name: null,
    address: null,
    typeId: null,
    manufacturerId: null,
    hasCopyright: null,
    warrantyEndDate: null,
  }
}

/** Points a new floor / room / asset (or a moved asset) at its parent: an existing place or a new one's line. */
export function placedIn(line: Line, ref: string): Line {
  const at = isNew(ref) ? null : idOf(ref)
  const parentKey = isNew(ref) ? ref : null
  if (line.kind === 'add_floor') return { ...line, buildingId: at, parentKey }
  if (line.kind === 'add_room') return { ...line, floorId: at, parentKey }
  return { ...line, roomId: at, parentKey }
}

/** The line as the API takes it (without what the server added). */
export function toRequest({
  at: _at,
  problem: _problem,
  targetLabel: _label,
  photoUrl: _photoUrl,
  ...line
}: Line): ChangeItemRequest {
  return line
}
