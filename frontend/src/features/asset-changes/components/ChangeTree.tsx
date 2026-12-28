import { useState, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import { assetDetailPath, paths } from '@/app/paths'
import type { BuildingNode } from '@/features/facilities'
import { FloorPlanImage, FloorPlanView } from '@/features/facilities/components/FloorPlan'
import {
  RoomKindLegend,
  TreeDot,
  TreePill,
  TreeTile,
} from '@/features/facilities/components/TreeLook'
import { useFloorPlan } from '@/features/facilities/hooks'
import {
  Badge,
  Button,
  ConfirmDialog,
  EmptyBlock,
  Icon,
  type IconName,
  LinkButton,
  SearchInput,
} from '@/shared/ui'
import { formatAssetCode } from '@/shared/utils/asset-code'
import { cn } from '@/shared/utils/cn'
import { formatDate } from '@/shared/utils/format'
import { useKeptState } from '@/shared/utils/trail'
import { useRoomAssets } from '../hooks'
import {
  assetRows,
  buildingRows,
  chain,
  changedAssets,
  changesAt,
  emptyLine,
  floorRows,
  indexTree,
  MAX_LINES,
  nameBefore,
  nextKey,
  parentRef,
  placedIn,
  roomRows,
  withoutLine,
  type Line,
  type Row,
  type TreeIndex,
} from '../tree'
import {
  ROOM_KIND_LABELS,
  type AssetInfo,
  type AssetTypeOption,
  type ManufacturerOption,
  type RoomAsset,
} from '../types'
import { AssetDialog } from './AssetDialog'
import {
  ElevatorsDialog,
  FloorPlanDialog,
  FloorsDialog,
  MoveDialog,
  PlaceDialog,
  RoomsDialog,
  type Level,
} from './PlaceDialogs'

const NOUN: Record<Level, string> = {
  building: 'building',
  floor: 'floor',
  room: 'room',
  asset: 'asset',
}
const BELOW = { building: 'floor', floor: 'room' } as const
/** A room with more assets than this shows them in one folder per type. */
const FLAT_ASSETS = 8
const GROUP_SHOWN = 5

/** What is selected; an asset is named with the room it is shown in (a moving one is in two). */
interface Place {
  level: Level
  ref: string
  room: string | null
}

interface Node {
  level: 'building' | 'floor' | 'room'
  row: Row
  children: Node[]
  open: boolean
}

type DialogState =
  | { type: 'place'; level: 'building' | 'floor' | 'room'; row: Row | null; area?: boolean }
  | { type: 'floors' | 'rooms' | 'elevators' | 'plan'; row: Row }
  | { type: 'asset'; room: string; row: Row | null; asset: RoomAsset | null }
  | { type: 'move'; room: string; row: Row; asset: RoomAsset | null }
  | { type: 'delete'; level: Level; row: Row }
  // New elevators, filled in one after the other.
  | { type: 'queue'; keys: string[]; at: number }

/**
 * The buildings as a file explorer (team note 23/12, replaces the drill-down of 21/12): arrows open a building, a floor
 * or a room; a click selects it and the panel beside the tree shows its details and what can be done. A change list is
 * laid over it: new, edited, deleted and moved things are marked where they are, a dot shows a change further down. With
 * onChange the staff edit it (each edit changes the lines); without, it is read only (the Buildings page, a manager's
 * review). The selection is in the URL (?building=b1&floor=f3&room=n4&asset=a9), so Back and a reload keep it.
 *
 * With `changes` it shows only what the list changes, and the places on the way to it (Leader 28/12): "asked" for a list
 * still to be applied, "made" for an approved one (its lines through beforeApproval).
 */
export function ChangeTree({
  tree,
  lines,
  onChange,
  types,
  makers,
  assetLinks = false,
  changes,
}: {
  tree: BuildingNode[]
  lines: Line[]
  onChange?: (lines: Line[]) => void
  types: AssetTypeOption[]
  makers: ManufacturerOption[]
  /** Managers and Administrators can open the asset list of a room. */
  assetLinks?: boolean
  changes?: 'asked' | 'made'
}) {
  const [params, setParams] = useSearchParams()
  const [search, setSearch] = useKeptState('search', '')
  const [dialog, setDialog] = useState<DialogState | null>(null)
  const index = indexTree(tree)
  const touched = changesAt(lines, index)
  const dirty = new Set(touched.keys())
  const parents = new Set(lines.map(parentRef))
  const editable = onChange !== undefined

  const place = placeOf(params) ?? onlyBuilding(tree, lines)
  const upOf = (p: Place | null) => (p ? chain(p.room ?? p.ref, lines, index) : [])
  // What the URL points at is open from the start; so is what a short list changes.
  const [openAtFirst] = useState(() => new Set(upOf(place)))
  const [open, setOpen] = useKeptState<Record<string, boolean>>(
    changes ? 'openChanges' : 'open',
    {},
  )
  const isOpen = (level: Node['level'], ref: string) =>
    open[ref] ??
    (openAtFirst.has(ref) ||
      (changes !== undefined && lines.length <= 40) ||
      (dirty.has(ref) && (level === 'building' || (lines.length <= 40 && level === 'floor'))))

  const select = (next: Place, inLines = lines) => {
    const p = new URLSearchParams(params)
    for (const key of ['building', 'floor', 'room', 'asset']) p.delete(key)
    const down = chain(next.room ?? next.ref, inLines, index).reverse()
    ;(['building', 'floor', 'room'] as const).forEach((key, i) => {
      if (down[i]) p.set(key, down[i])
    })
    if (next.level === 'asset') p.set('asset', next.ref)
    setParams(p, { replace: true })
    setOpen((o) => ({ ...o, ...Object.fromEntries(down.map((ref) => [ref, true])) }))
  }

  const allRows = (level: Node['level'], parent: string | null) =>
    level === 'building'
      ? buildingRows(tree, lines, dirty)
      : level === 'floor'
        ? floorRows(tree, parent!, lines, dirty)
        : roomRows(tree, parent!, lines, dirty)
  const rowsOf = (level: Node['level'], parent: string | null) =>
    changes
      ? allRows(level, parent)
          .filter((r) => r.mark || r.dirty)
          .map((r) => changedRow(r, touched))
      : allRows(level, parent)

  // A search shows the places that match, those they are in and what is inside them.
  const words = search.trim().toLowerCase()
  const build = (level: Node['level'], parent: string | null, inMatch: boolean): Node[] =>
    rowsOf(level, parent).flatMap((row) => {
      const matches = inMatch || !words || row.name.toLowerCase().includes(words)
      const opened = isOpen(level, row.ref)
      const children =
        level !== 'room' && (words || opened) ? build(BELOW[level], row.ref, matches) : []
      if (!matches && children.length === 0) return []
      return [{ level, row, children, open: words && !matches ? true : opened }]
    })
  const nodes = build('building', null, false)

  const onRow = (next: Place, opened: boolean) => {
    const again = place?.ref === next.ref && place.room === next.room
    if (again && next.level !== 'asset') setOpen((o) => ({ ...o, [next.ref]: !opened }))
    else select(next)
  }

  const renderNode = (n: Node, depth: number): ReactNode => (
    <li key={n.row.ref}>
      <TreeRow
        depth={depth}
        row={n.row}
        made={changes === 'made'}
        tile={<TreeTile small level={n.level} kind={n.row.kind} />}
        open={
          (n.row.stats?.[0]?.value ?? 0) > 0 || (!changes && parents.has(n.row.ref)) ? n.open : null
        }
        selected={place?.level !== 'asset' && place?.ref === n.row.ref}
        onToggle={() => setOpen((o) => ({ ...o, [n.row.ref]: !n.open }))}
        onSelect={() => onRow({ level: n.level, ref: n.row.ref, room: null }, n.open)}
      />
      {n.open && n.level !== 'room' && n.children.length > 0 && (
        <ul>{n.children.map((c) => renderNode(c, depth + 1))}</ul>
      )}
      {n.open && n.level === 'room' && (
        <RoomAssets
          roomRef={n.row.ref}
          changes={changes}
          lines={lines}
          index={index}
          types={types}
          depth={depth + 1}
          selected={place?.level === 'asset' && place.room === n.row.ref ? place.ref : null}
          onSelect={(ref) => onRow({ level: 'asset', ref, room: n.row.ref }, false)}
        />
      )}
    </li>
  )

  const change = (next: Line[]) => onChange?.(next)
  const level = place?.level
  const row =
    place && level !== 'asset'
      ? (rowsOf(
          level as Node['level'],
          level === 'building' ? null : (upOf(place)[1] ?? null),
        ).find((r) => r.ref === place.ref) ?? null)
      : null
  const gone = upOf(place).some((ref) => isDeleted(ref, lines))

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center gap-2">
        <SearchInput
          label="Search floors and rooms"
          placeholder="Search floors and rooms"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        {editable && (
          <Button
            variant="secondary"
            onClick={() => setDialog({ type: 'place', level: 'building', row: null })}
          >
            <Icon name="plus" /> New building
          </Button>
        )}
      </div>

      <div className="grid items-start gap-4 lg:grid-cols-[minmax(0,1fr)_340px]">
        <div className="flex min-w-0 flex-col gap-3">
          {nodes.length === 0 ? (
            <EmptyBlock>
              {words
                ? 'Nothing matches.'
                : changes
                  ? 'No change to show here.'
                  : 'No building here yet.'}
            </EmptyBlock>
          ) : (
            <ul
              aria-label={changes ? 'Changes' : 'Buildings'}
              className="border-border bg-surface rounded-card flex flex-col overflow-hidden border py-1.5"
            >
              {nodes.map((n) => renderNode(n, 0))}
            </ul>
          )}
          <RoomKindLegend />
        </div>

        {/* On a phone the panel stays at the bottom of the screen, under the tree. */}
        <aside
          aria-label="Details"
          className="border-border bg-surface rounded-card sticky bottom-3 max-h-[38vh] overflow-y-auto border p-4 lg:top-4 lg:bottom-auto lg:max-h-[calc(100vh-2rem)]"
        >
          {place?.level === 'asset' ? (
            <AssetPanel
              key={`${place.room}/${place.ref}`}
              place={place}
              changes={changes}
              lines={lines}
              index={index}
              types={types}
              makers={makers}
              editable={editable}
              onEdit={(r, asset) => setDialog({ type: 'asset', room: place.room!, row: r, asset })}
              onMove={(r, asset) => setDialog({ type: 'move', room: place.room!, row: r, asset })}
              onDelete={(r) => setDialog({ type: 'delete', level: 'asset', row: r })}
              onUndo={(r) => change(withoutLine(lines, r.line!.key))}
            />
          ) : row && level ? (
            <PlacePanel
              level={level as Node['level']}
              row={row}
              tree={tree}
              assetLinks={assetLinks}
              changes={changes}
              actions={
                editable && {
                  canAdd: !gone,
                  open: setDialog,
                  undo: () => change(withoutLine(lines, row.line!.key)),
                }
              }
            />
          ) : (
            <p className="text-muted text-sm">
              {changes
                ? 'Pick a change to see its details.'
                : 'Pick a building, a floor, a room or an asset.'}
            </p>
          )}
        </aside>
      </div>

      {dialog && editable && (
        <ChangeDialog
          key={dialog.type === 'queue' ? dialog.keys[dialog.at] : dialog.type}
          state={dialog}
          lines={lines}
          tree={tree}
          index={index}
          selected={place?.level === 'asset' ? null : (place?.ref ?? null)}
          types={types}
          makers={makers}
          onClose={() => setDialog(null)}
          onDone={(next, then) => {
            change(next)
            setDialog(then?.dialog ?? null)
            if (then?.select) select(then.select, next)
          }}
        />
      )}
    </div>
  )
}

/** The place in the URL. Links from before the explorer have a bare id ("5"). */
function placeOf(params: URLSearchParams): Place | null {
  const get = (key: string, letter: string) => {
    const v = params.get(key)
    return v && /^\d+$/.test(v) ? `${letter}${v}` : v
  }
  const room = get('room', 'r')
  const asset = get('asset', 'a')
  if (asset && room) return { level: 'asset', ref: asset, room }
  if (room) return { level: 'room', ref: room, room: null }
  const floor = get('floor', 'f')
  if (floor) return { level: 'floor', ref: floor, room: null }
  const building = get('building', 'b')
  return building ? { level: 'building', ref: building, room: null } : null
}

/** With one building there is nothing to pick: it is open at once. */
function onlyBuilding(tree: BuildingNode[], lines: Line[]): Place | null {
  return tree.length === 1 && !lines.some((l) => l.kind === 'add_building')
    ? { level: 'building', ref: `b${tree[0]!.id}`, room: null }
    : null
}

const isDeleted = (ref: string, lines: Line[]) =>
  lines.some(
    (l) =>
      (l.kind === 'delete_building' && `b${l.buildingId}` === ref) ||
      (l.kind === 'delete_floor' && `f${l.floorId}` === ref) ||
      (l.kind === 'delete_room' && `r${l.roomId}` === ref),
  )

/** A row of the tree of changes: how many changes are inside, and the name it had. */
function changedRow(row: Row, touched: Map<string, Set<string>>): Row {
  const inside = [...(touched.get(row.ref) ?? [])].filter((key) => key !== row.line?.key).length
  return {
    ...withNameBefore(row),
    dirty: false,
    alert: false,
    stats: inside > 0 ? [{ icon: 'swap', value: inside, label: 'Changes inside' }] : [],
  }
}

function withNameBefore(row: Row): Row {
  const before = row.mark && row.mark !== 'new' && row.line ? nameBefore(row.line) : null
  return before && before !== row.name && !row.note ? { ...row, note: `Was ${before}` } : row
}

/** One line of the tree: the arrow, a small icon, the name, marks and a few numbers. */
function TreeRow({
  depth,
  row,
  tile,
  open,
  selected,
  made = false,
  onToggle,
  onSelect,
}: {
  depth: number
  row: Row
  tile: ReactNode
  /** null = nothing inside, no arrow. */
  open: boolean | null
  selected: boolean
  /** The change is already made (an approved list). */
  made?: boolean
  onToggle?: () => void
  onSelect: () => void
}) {
  return (
    <div
      className={cn('flex items-center pr-3', selected ? 'bg-accent-soft' : 'hover:bg-raised')}
      style={{ paddingLeft: 4 + depth * 20 }}
    >
      {open === null ? (
        <span className="w-8 flex-none" />
      ) : (
        <button
          type="button"
          aria-expanded={open}
          aria-label={`${open ? 'Close' : 'Open'} ${row.name}`}
          onClick={onToggle}
          className="text-muted hover:text-ink flex h-10 w-8 flex-none items-center justify-center"
        >
          <Icon
            name="chevron"
            className={cn('size-4 transition-transform duration-150', open && 'rotate-90')}
          />
        </button>
      )}
      <button
        type="button"
        aria-current={selected || undefined}
        onClick={onSelect}
        className="flex min-h-10 min-w-0 flex-1 items-center gap-2 py-1 text-left"
      >
        {tile}
        <span className="flex min-w-0 flex-1 flex-col">
          <span className="flex min-w-0 items-center gap-2">
            <span
              className={cn(
                'text-ink truncate text-sm font-medium',
                row.mark === 'deleted' && 'line-through',
              )}
            >
              {row.name}
            </span>
            {row.mark && <MarkBadge mark={row.mark} made={made} />}
            {row.dirty && !row.mark && <TreeDot tone="change" label="Something inside changes" />}
            {row.alert && <TreeDot tone="alert" label="Open case" />}
          </span>
          {row.note && <span className="text-muted text-xs">{row.note}</span>}
          {row.problem && <span className="text-negative text-xs">{row.problem}</span>}
        </span>
        {(row.quantity ?? 1) > 1 && (
          <TreePill icon="layers" value={`×${row.quantity}`} label="Lot" />
        )}
        {row.stats?.map((st, i) => (
          <span key={st.label} className={cn(i < row.stats!.length - 1 && 'hidden sm:block')}>
            <TreePill icon={st.icon} value={st.value} label={st.label} />
          </span>
        ))}
      </button>
    </div>
  )
}

/** The assets of an open room; many of them are put in one folder per type. */
function RoomAssets({
  roomRef,
  changes,
  lines,
  index,
  types,
  depth,
  selected,
  onSelect,
}: {
  roomRef: string
  /** Only the assets the list changes: they are known from its lines, the room is not read. */
  changes?: 'asked' | 'made'
  lines: Line[]
  index: TreeIndex
  types: AssetTypeOption[]
  depth: number
  selected: string | null
  onSelect: (ref: string) => void
}) {
  const id = changes ? null : roomIdOf(roomRef)
  const assets = useRoomAssets(id)
  const [open, setOpen] = useState<Record<string, boolean>>({})
  const [more, setMore] = useState<Record<string, boolean>>({})
  const indent = { paddingLeft: 36 + depth * 20 }
  if (id !== null && assets.isPending)
    return (
      <p className="text-muted py-2 text-sm" style={indent}>
        Loading…
      </p>
    )
  if (id !== null && assets.error)
    return (
      <p className="text-negative flex items-center gap-2 py-1 text-sm" style={indent}>
        The assets could not be loaded.
        <Button variant="ghost" onClick={() => void assets.refetch()}>
          Retry
        </Button>
      </p>
    )
  const rows = changes
    ? assetRows(roomRef, changedAssets(roomRef, lines), lines, index).map(withNameBefore)
    : assetRows(roomRef, assets.data ?? [], lines, index)
  if (rows.length === 0) return null

  const typeOf = (row: Row) => {
    const a = row.id !== null ? assets.data?.find((x) => x.id === row.id) : undefined
    const t = types.find((x) => x.id === row.typeId)
    const name = t?.name ?? row.line?.typeName ?? a?.typeName ?? 'Other'
    return { name, icon: assetIcon(`${t?.categoryName ?? a?.categoryName ?? ''} ${name}`) }
  }
  const asset = (row: Row, at: number) => (
    <li key={row.ref}>
      <TreeRow
        depth={at}
        row={row}
        made={changes === 'made'}
        tile={<TreeTile small icon={typeOf(row).icon} />}
        open={null}
        selected={selected === row.ref}
        onSelect={() => onSelect(row.ref)}
      />
    </li>
  )
  if (changes || rows.length <= FLAT_ASSETS) return <ul>{rows.map((r) => asset(r, depth))}</ul>

  const groups: { name: string; icon: IconName; rows: Row[] }[] = []
  for (const row of rows) {
    const t = typeOf(row)
    const g = groups.find((x) => x.name === t.name)
    if (g) g.rows.push(row)
    else groups.push({ ...t, rows: [row] })
  }
  return (
    <ul>
      {groups.map((g) => {
        const holds = g.rows.some((r) => r.ref === selected || r.mark || r.problem)
        const isOpen = open[g.name] ?? holds
        const all = more[g.name] ?? g.rows.slice(GROUP_SHOWN).some((r) => r.ref === selected)
        const toggle = () => setOpen((o) => ({ ...o, [g.name]: !isOpen }))
        return (
          <li key={g.name}>
            <TreeRow
              depth={depth}
              row={{
                ref: g.name,
                id: null,
                name: g.name,
                sub: null,
                mark: null,
                line: null,
                dirty: g.rows.some((r) => r.mark),
                note: null,
                problem: null,
                alert: g.rows.some((r) => r.alert),
                stats: [{ icon: 'box', value: g.rows.length, label: 'Assets' }],
              }}
              tile={<TreeTile small icon={g.icon} />}
              open={isOpen}
              selected={false}
              onToggle={toggle}
              onSelect={toggle}
            />
            {isOpen && (
              <ul>
                {(all ? g.rows : g.rows.slice(0, GROUP_SHOWN)).map((r) => asset(r, depth + 1))}
                {!all && g.rows.length > GROUP_SHOWN && (
                  <li>
                    <button
                      type="button"
                      onClick={() => setMore((m) => ({ ...m, [g.name]: true }))}
                      className="text-accent-ink min-h-10 text-sm font-semibold"
                      style={{ paddingLeft: 36 + (depth + 1) * 20 }}
                    >
                      +{g.rows.length - GROUP_SHOWN} more
                    </button>
                  </li>
                )}
              </ul>
            )}
          </li>
        )
      })}
    </ul>
  )
}

const roomIdOf = (ref: string) => (ref.startsWith('r') ? Number(ref.slice(1)) : null)

function PanelTitle({
  tile,
  row,
  sub,
  made = false,
}: {
  tile: ReactNode
  row: Row
  sub: string | null
  made?: boolean
}) {
  return (
    <div className="flex items-start gap-3">
      {tile}
      <div className="min-w-0 flex-1">
        <h2 className="text-section truncate font-semibold" title={row.name}>
          {row.name}
        </h2>
        {sub && <p className="text-muted text-sm">{sub}</p>}
        {row.mark && <MarkBadge mark={row.mark} made={made} />}
      </div>
    </div>
  )
}

/** Edit, then Undo (a changed thing) or Delete. */
function PanelEnd({
  row,
  onEdit,
  onUndo,
  onDelete,
  children,
}: {
  row: Row
  onEdit: () => void
  onUndo: () => void
  onDelete: () => void
  children?: ReactNode
}) {
  const deleted = row.mark === 'deleted'
  return (
    <div className="border-rule flex flex-wrap gap-2 border-t pt-3">
      {!deleted && (
        <Button variant="secondary" onClick={onEdit}>
          <Icon name="compose" /> Edit
        </Button>
      )}
      {!deleted && children}
      {row.line !== null && row.mark !== 'new' ? (
        <Button variant="secondary" onClick={onUndo}>
          <Icon name="back" /> Undo
        </Button>
      ) : (
        <Button variant="danger" onClick={onDelete}>
          <Icon name="close" /> {row.mark === 'new' ? 'Remove' : 'Delete'}
        </Button>
      )}
    </div>
  )
}

/** The selected building, floor, room or area. */
function PlacePanel({
  level,
  row,
  tree,
  assetLinks,
  changes,
  actions,
}: {
  level: Node['level']
  row: Row
  tree: BuildingNode[]
  assetLinks: boolean
  changes?: 'asked' | 'made'
  /** Nothing new goes into a place marked deleted (canAdd). */
  actions: false | { canAdd: boolean; open: (d: DialogState) => void; undo: () => void }
}) {
  const add = (icon: IconName, label: string, dialog: DialogState) =>
    actions && (
      <Button key={label} variant="secondary" onClick={() => actions.open(dialog)}>
        <Icon name={icon} /> {label}
      </Button>
    )
  // Once approved, the tree already has the new values: there is nothing left to compare.
  const edits = row.mark === 'edited' && changes !== 'made' ? editedValues(level, row, tree) : []
  return (
    <div className="flex flex-col gap-4">
      <PanelTitle
        tile={<TreeTile level={level} kind={row.kind} />}
        made={changes === 'made'}
        row={row}
        sub={level === 'building' ? row.sub : level === 'room' ? roomLine(row) : null}
      />
      {row.problem && <p className="text-negative text-sm">{row.problem}</p>}
      {edits.length > 0 && <InfoList title="Changes" rows={edits} />}
      {level === 'building' ? (
        <InfoList
          title={edits.length > 0 ? 'Building' : undefined}
          rows={buildingInfo(row, tree)}
        />
      ) : (
        <div className="flex flex-wrap gap-1.5">
          {(changes ? [] : (row.stats ?? [])).map((st) => (
            <TreePill
              key={st.label}
              icon={st.icon}
              value={`${st.value} ${st.label.toLowerCase()}`}
              label={st.label}
            />
          ))}
        </div>
      )}
      {level === 'floor' && (
        <FloorPlanBox
          row={row}
          tree={tree}
          onEdit={actions && actions.canAdd ? () => actions.open({ type: 'plan', row }) : undefined}
        />
      )}
      {actions && actions.canAdd && (
        <div className="flex flex-wrap gap-2">
          {level === 'building' && [
            add('layers', 'Add floors', { type: 'floors', row }),
            add('plus', 'New floor', { type: 'place', level: 'floor', row: null }),
          ]}
          {level === 'floor' && [
            add('door', 'Add rooms', { type: 'rooms', row }),
            add('plus', 'New room', { type: 'place', level: 'room', row: null }),
            add('area', 'New area', { type: 'place', level: 'room', row: null, area: true }),
          ]}
          {level === 'room' && [
            add('plus', 'New asset', { type: 'asset', room: row.ref, row: null, asset: null }),
            row.kind !== 'leased' && add('lift', 'Elevators', { type: 'elevators', row }),
          ]}
        </div>
      )}
      {assetLinks && level === 'room' && row.id !== null && (
        <LinkButton
          variant="secondary"
          className="self-start"
          to={`${paths.assets}?roomId=${row.id}`}
        >
          <Icon name="list" /> Asset list
        </LinkButton>
      )}
      {actions && (
        <PanelEnd
          row={row}
          onEdit={() => actions.open({ type: 'place', level, row })}
          onUndo={actions.undo}
          onDelete={() => actions.open({ type: 'delete', level, row })}
        />
      )}
    </div>
  )
}

/** What an edit changes, "old → new"; only the values that differ. */
function editedValues(level: Node['level'], row: Row, tree: BuildingNode[]): [string, string][] {
  const l = row.line!
  const text = (v: string | number | null | undefined) => (v == null || v === '' ? '—' : String(v))
  const area = (v: number | null | undefined) => (v == null ? '—' : squareMetres(v))
  const rows: [string, string, string][] = []
  const floors = tree.flatMap((b) => b.floors)
  if (level === 'building') {
    const b = tree.find((x) => x.id === row.id)
    if (!b) return []
    rows.push(
      ['Name', b.name, text(l.name)],
      ['Address', text(b.address), text(l.address)],
      ['Area', area(b.areaM2), area(l.areaM2)],
      ['In use since', text(b.yearInUse), text(l.yearInUse)],
      ['Basements', text(b.basementFloors), text(l.basementFloors)],
      ['Staircases', text(b.stairCount), text(l.stairCount)],
    )
  } else if (level === 'floor') {
    const f = floors.find((x) => x.id === row.id)
    if (!f) return []
    rows.push(['Name', f.floorNumber, text(l.name)])
    if ((f.planPath ?? null) !== (l.photo ?? null))
      rows.push(['Floor plan', f.planPath ? 'Image' : '—', l.photo ? 'New image' : '—'])
  } else {
    const r = floors.flatMap((f) => f.rooms).find((x) => x.id === row.id)
    if (!r) return []
    rows.push(
      ['Name', r.roomNumber, text(l.name)],
      ['Kind', ROOM_KIND_LABELS[r.kind ?? 'leased'], ROOM_KIND_LABELS[l.roomKind ?? 'leased']],
      ['Area', area(r.areaM2), area(l.areaM2)],
    )
  }
  return rows
    .filter(([, before, after]) => before !== after)
    .map(([label, before, after]) => [label, `${before} → ${after}`])
}

const squareMetres = (v: number) => `${v.toLocaleString('en-US')} m²`
const roomLine = (row: Row) =>
  [ROOM_KIND_LABELS[row.kind ?? 'leased'], row.areaM2 != null && squareMetres(row.areaM2)]
    .filter(Boolean)
    .join(', ')

/** The building's specs; its floors, rooms and lifts are counted by the server (a new one: what the list adds). */
function buildingInfo(row: Row, tree: BuildingNode[]): [string, string][] {
  const b = tree.find((x) => x.id === row.id)
  const typed = row.line && row.line.kind !== 'delete_building' ? row.line : b
  const rows: [string, string | null][] = [
    ['Area', typed?.areaM2 != null ? squareMetres(typed.areaM2) : null],
    ['In use since', typed?.yearInUse != null ? String(typed.yearInUse) : null],
    ['Floors', String(b ? b.floorCount : (row.stats?.[0]?.value ?? 0))],
    ['Basements', typed?.basementFloors != null ? String(typed.basementFloors) : null],
    ['Rooms', b ? String(b.roomCount) : null],
    ['Elevators', b ? String(b.liftCount) : null],
    ['Staircases', typed?.stairCount != null ? String(typed.stairCount) : null],
  ]
  return rows.filter((r): r is [string, string] => r[1] !== null)
}

/** The floor plan of the floor: the one the list brings, or the stored one. */
function FloorPlanBox({
  row,
  tree,
  onEdit,
}: {
  row: Row
  tree: BuildingNode[]
  onEdit?: () => void
}) {
  const { photo, url, stored } = planOf(row, tree)
  return (
    <div className="flex flex-col gap-2">
      <div className="flex items-center justify-between gap-2">
        <span className="text-sm font-medium">Floor plan</span>
        {onEdit && (
          <Button variant="ghost" onClick={onEdit}>
            <Icon name={photo ? 'compose' : 'plus'} /> {photo ? 'Change' : 'Upload'}
          </Button>
        )}
      </div>
      {url ? (
        <FloorPlanImage url={url} floor={row.name} />
      ) : stored !== null ? (
        <FloorPlanView floorId={stored} floor={row.name} />
      ) : (
        <p className="text-muted text-sm">None yet.</p>
      )}
    </div>
  )
}

/** photo: the image or stored path the floor will have; url: ready to show; stored: the floor whose saved plan it is. */
function planOf(row: Row, tree: BuildingNode[]) {
  const floor = tree.flatMap((b) => b.floors).find((f) => f.id === row.id)
  const line = row.line && row.line.kind !== 'delete_floor' ? row.line : null
  const photo = line ? (line.photo ?? null) : (floor?.planPath ?? null)
  const url = photo?.startsWith('data:') ? photo : photo ? (line?.photoUrl ?? null) : null
  return { photo, url, stored: photo && !url && photo === floor?.planPath ? floor.id : null }
}

/** The selected asset: as it is now and what the list makes of it. */
function AssetPanel({
  place,
  changes,
  lines,
  index,
  types,
  makers,
  editable,
  onEdit,
  onMove,
  onDelete,
  onUndo,
}: {
  place: Place
  changes?: 'asked' | 'made'
  lines: Line[]
  index: TreeIndex
  types: AssetTypeOption[]
  makers: ManufacturerOption[]
  editable: boolean
  onEdit: (row: Row, asset: RoomAsset | null) => void
  onMove: (row: Row, asset: RoomAsset | null) => void
  onDelete: (row: Row) => void
  onUndo: (row: Row) => void
}) {
  const id = roomIdOf(place.room!)
  const assets = useRoomAssets(id)
  if (id !== null && assets.isPending) return <p className="text-muted text-sm">Loading…</p>
  const here = assets.data ?? []
  // An asset the list has deleted is no longer in its room; the tree of changes still shows it.
  const deleted = changes
    ? changedAssets(place.room!, lines).filter((a) => !here.some((x) => x.id === a.id))
    : []
  const row = assetRows(place.room!, [...here, ...deleted], lines, index).find(
    (r) => r.ref === place.ref,
  )
  if (changes && row && !row.mark)
    return <p className="text-muted text-sm">Pick a change to see its details.</p>
  if (!row) return <p className="text-muted text-sm">This asset is no longer here.</p>
  const asset = assets.data?.find((a) => a.id === row.id) ?? null
  const line = row.line
  const edited = line && (line.kind === 'add_asset' || line.kind === 'edit_asset')
  // A read-only page has no option lists: the names saved with the line are used.
  const type = types.find((x) => x.id === row.typeId)
  const typeName = type?.name ?? line?.typeName ?? asset?.typeName ?? '—'
  const makerOf = (l: Line) =>
    makers.find((m) => m.id === l.manufacturerId)?.name ?? l.manufacturerName ?? 'Unknown'
  const photoUrl = line?.photo?.startsWith('data:')
    ? line.photo
    : (line?.photoUrl ?? asset?.info?.photoUrl)
  return (
    <div className="flex flex-col gap-4 text-sm">
      <PanelTitle
        tile={
          <TreeTile icon={assetIcon(`${type?.categoryName ?? asset?.categoryName} ${typeName}`)} />
        }
        row={row}
        made={changes === 'made'}
        sub={row.id ? formatAssetCode(row.id) : 'Gets its code when approved'}
      />
      {row.note && <p className="text-muted">{row.note}</p>}
      {row.problem && <p className="text-negative">{row.problem}</p>}
      {photoUrl && (
        <img
          src={photoUrl}
          alt={`Photo of ${row.name}`}
          className="border-rule max-h-40 self-start rounded-lg border object-cover"
        />
      )}
      {edited && (
        <InfoList
          title={asset && changes !== 'made' ? 'After approval' : undefined}
          rows={[
            ['Name', line.name ?? '—'],
            ['Type', typeName],
            ['Manufacturer', makerOf(line)],
            ['Service', line.hasCopyright ? 'Maker only' : 'Anyone'],
            ['Warranty until', formatDate(line.warrantyEndDate)],
            ...detailRows(line.quantity ?? 1, {
              serialNumber: line.serialNumber ?? null,
              model: line.model ?? null,
              productionDate: line.productionDate ?? null,
              installDate: line.installDate ?? null,
              specs: line.specs ?? [],
            }),
          ]}
        />
      )}
      {asset && !(edited && changes === 'made') && (
        <InfoList
          title={edited ? 'Now' : undefined}
          rows={[
            ['Name', asset.name],
            ['Type', asset.typeName],
            ['Manufacturer', asset.manufacturerName ?? 'Unknown'],
            ['Service', asset.hasCopyright ? 'Maker only' : 'Anyone'],
            ['Warranty until', formatDate(asset.warrantyEndDate)],
            ...detailRows(asset.quantity, asset.info),
            ['Open cases', String(asset.openCases)],
          ]}
        />
      )}
      {row.id !== null && (
        <LinkButton variant="ghost" className="-ml-3 self-start" to={assetDetailPath(row.id)}>
          <Icon name="arrowRight" /> Asset page
        </LinkButton>
      )}
      {editable && (
        <PanelEnd
          row={row}
          onEdit={() => onEdit(row, asset)}
          onUndo={() => onUndo(row)}
          onDelete={() => onDelete(row)}
        >
          <Button variant="secondary" onClick={() => onMove(row, asset)}>
            <Icon name="swap" /> Move
          </Button>
        </PanelEnd>
      )}
    </div>
  )
}

/** Council 21/12: the asset's own details, only those filled in (a lot shows its quantity). */
function detailRows(
  quantity: number,
  info: Pick<
    AssetInfo,
    'serialNumber' | 'model' | 'productionDate' | 'installDate' | 'specs'
  > | null,
): [string, string][] {
  const rows: [string, string | null | undefined][] = [
    ['Quantity', quantity > 1 ? `${quantity} (one lot)` : null],
    ['Model', info?.model],
    ['Serial number', info?.serialNumber],
    ['Production date', info?.productionDate ? formatDate(info.productionDate) : null],
    ['Installed on', info?.installDate ? formatDate(info.installDate) : null],
    ...(info?.specs ?? []).map((s): [string, string] => [s.name, s.value]),
  ]
  return rows.filter((r): r is [string, string] => !!r[1])
}

function InfoList({ title, rows }: { title?: string; rows: [string, string][] }) {
  return (
    <div>
      {title && <div className="text-muted mb-2 text-xs">{title}</div>}
      <dl className="flex flex-col gap-2">
        {rows.map(([label, value]) => (
          <div key={label} className="flex items-baseline justify-between gap-3">
            <dt className="text-muted">{label}</dt>
            <dd className="text-right">{value}</dd>
          </div>
        ))}
      </dl>
    </div>
  )
}

const MARKS: Record<
  NonNullable<Row['mark']>,
  { label: string; tone: 'positive' | 'accent' | 'negative' | 'warning' }
> = {
  new: { label: 'New', tone: 'positive' },
  edited: { label: 'Edited', tone: 'accent' },
  deleted: { label: 'Will be deleted', tone: 'negative' },
  'moving-out': { label: 'Moving out', tone: 'warning' },
  'moving-in': { label: 'Moving here', tone: 'positive' },
}

/** Of an approved list: what was asked is done. */
const MADE: Partial<Record<NonNullable<Row['mark']>, string>> = {
  deleted: 'Deleted',
  'moving-out': 'Moved out',
  'moving-in': 'Moved here',
}

function MarkBadge({ mark, made }: { mark: NonNullable<Row['mark']>; made: boolean }) {
  const { label, tone } = MARKS[mark]
  return <Badge tone={tone}>{(made && MADE[mark]) || label}</Badge>
}

/** A type's icon from its category and name; anything else is a box. */
function assetIcon(text: string): IconName {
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

const DELETE_KIND = {
  building: 'delete_building',
  floor: 'delete_floor',
  room: 'delete_room',
  asset: 'retire_asset',
} as const
const ADD_KIND = {
  floor: 'add_floor',
  room: 'add_room',
} as const

/** The edit line of an existing asset as it is now (an edit or a move starts from it). */
function assetLine(a: RoomAsset, roomRef: string, key: string, makers: ManufacturerOption[]): Line {
  return placedIn(
    {
      ...emptyLine('edit_asset', key),
      assetId: a.id,
      name: a.name,
      typeId: a.typeId,
      manufacturerId: makers.find((m) => m.name === a.manufacturerName)?.id ?? null,
      hasCopyright: a.hasCopyright,
      warrantyEndDate: a.warrantyEndDate,
      quantity: a.quantity,
      serialNumber: a.info?.serialNumber ?? null,
      model: a.info?.model ?? null,
      productionDate: a.info?.productionDate ?? null,
      installDate: a.info?.installDate ?? null,
      photo: a.info?.photoPath ?? null,
      specs: a.info?.specs ?? [],
      targetUpdatedAt: a.info?.updatedAt ?? null,
    },
    roomRef,
  )
}

/** The edit line of an existing building starts from its name, address and specs as they are now. */
function buildingStart(tree: BuildingNode[], id: number, name: string, sub: string | null) {
  const b = tree.find((x) => x.id === id)
  return {
    buildingId: id,
    name,
    address: sub === 'No address' ? null : sub,
    areaM2: b?.areaM2 ?? null,
    basementFloors: b?.basementFloors ?? null,
    stairCount: b?.stairCount ?? null,
    yearInUse: b?.yearInUse ?? null,
  }
}

/** Puts a line in the list in place of the one with the same key (or of the one replaced). */
function put(lines: Line[], line: Line, replacing?: Line | null): Line[] {
  const key = replacing?.key ?? line.key
  return lines.some((l) => l.key === key)
    ? lines.map((l) => (l.key === key ? { ...line, key } : l))
    : [...lines, line]
}

type Then = { select?: Place; dialog?: DialogState }

function ChangeDialog({
  state,
  lines,
  tree,
  index,
  selected,
  types,
  makers,
  onClose,
  onDone,
}: {
  state: DialogState
  lines: Line[]
  tree: BuildingNode[]
  index: TreeIndex
  /** The selected place: new things go in it. */
  selected: string | null
  types: AssetTypeOption[]
  makers: ManufacturerOption[]
  onClose: () => void
  onDone: (lines: Line[], then?: Then) => void
}) {
  const key = nextKey(lines)
  const free = MAX_LINES - lines.length
  const none = new Set<string>()
  const plan = useFloorPlan(state.type === 'plan' ? planOf(state.row, tree).stored : null)

  /** Adds elevators to a room or area, then opens the form of the first one. */
  const elevatorType = pickElevator(types)
  const withElevators = (base: Line[], room: string, count: number): [Line[], Then] => {
    const up = chain(room, base, index)
    const building = up.at(-1)
    const inBuilding = (l: Line) => chain(parentRef(l), base, index).at(-1) === building
    const used = new Set(base.filter(inBuilding).map((l) => l.name?.toLowerCase()))
    const next = [...base]
    const keys: string[] = []
    let n = tree.find((b) => `b${b.id}` === building)?.liftCount ?? 0
    while (keys.length < count) {
      const name = `Elevator ${++n}`
      if (used.has(name.toLowerCase())) continue
      const line = placedIn(emptyLine('add_asset', nextKey(next)), room)
      next.push({ ...line, name, typeId: elevatorType!.id, hasCopyright: false, quantity: 1 })
      keys.push(line.key)
    }
    return [
      next,
      { select: { level: 'room', ref: room, room: null }, dialog: { type: 'queue', keys, at: 0 } },
    ]
  }

  switch (state.type) {
    case 'delete': {
      const { row, level } = state
      const removeNew = row.mark === 'new'
      return (
        <ConfirmDialog
          open
          onClose={onClose}
          title={removeNew ? `Remove the new ${NOUN[level]}` : `Delete ${NOUN[level]}`}
          description={
            removeNew
              ? `${row.name} leaves this list, with anything you added inside it.`
              : level === 'asset'
                ? `${row.name} is marked for deletion: once approved it leaves the lists, its history stays.`
                : `${row.name} is marked for deletion: once approved it is hidden everywhere (its history stays). Everything inside it must be deleted or moved in this list too.`
          }
          confirmLabel={removeNew ? 'Remove' : 'Mark for deletion'}
          onConfirm={() => {
            if (removeNew) return onDone(withoutLine(lines, row.line!.key))
            const target = {
              building: { buildingId: row.id },
              floor: { floorId: row.id },
              room: { roomId: row.id },
              asset: { assetId: row.id },
            }[level]
            onDone(put(lines, { ...emptyLine(DELETE_KIND[level], key), ...target }, row.line))
          }}
        />
      )
    }

    case 'move': {
      const { row, asset, room } = state
      const base = row.line ?? assetLine(asset!, room, key, makers)
      return (
        <MoveDialog
          tree={tree}
          lines={lines}
          index={index}
          current={parentRef(base)}
          name={row.name}
          onClose={onClose}
          onMove={(to) => {
            const next = put(lines, placedIn(base, to), row.line)
            onDone(next, { select: { level: 'asset', ref: row.ref, room: to } })
          }}
        />
      )
    }

    case 'floors': {
      const { row } = state
      const existing = floorRows(tree, row.ref, lines, none)
      return (
        <FloorsDialog
          building={row.name}
          basements={
            row.line?.basementFloors ?? tree.find((b) => b.id === row.id)?.basementFloors ?? 0
          }
          taken={existing.map((f) => f.name.replace(/^Floor /, ''))}
          free={free}
          onClose={onClose}
          onSave={(names) =>
            onDone(withNew(lines, names, 'add_floor', row.ref), {
              select: { level: 'building', ref: row.ref, room: null },
            })
          }
        />
      )
    }

    case 'rooms': {
      const { row } = state
      return (
        <RoomsDialog
          floor={row.name.replace(/^Floor /, '')}
          taken={roomRows(tree, row.ref, lines, none).map((r) => r.name)}
          free={free}
          onClose={onClose}
          onSave={(names) =>
            onDone(withNew(lines, names, 'add_room', row.ref), {
              select: { level: 'floor', ref: row.ref, room: null },
            })
          }
        />
      )
    }

    case 'elevators':
      return (
        <ElevatorsDialog
          place={state.row.name}
          free={elevatorType ? free : 0}
          onClose={onClose}
          onSave={(count) => onDone(...withElevators(lines, state.row.ref, count))}
        />
      )

    case 'plan': {
      const { row } = state
      const now = planOf(row, tree)
      return (
        <FloorPlanDialog
          key={plan.data ? 'loaded' : 'loading'}
          floor={row.name}
          photo={now.photo}
          photoUrl={now.url ?? plan.data?.url ?? null}
          onClose={onClose}
          onSave={(photo) =>
            onDone(
              put(
                lines,
                { ...placeLine('floor', row, tree, key), photo, photoUrl: null },
                row.line,
              ),
            )
          }
        />
      )
    }

    case 'queue': {
      const { keys, at } = state
      const line = lines.find((l) => l.key === keys[at])
      if (!line) return null
      const last = at === keys.length - 1
      return (
        <AssetDialog
          title={`${line.name} (${at + 1} of ${keys.length})`}
          line={line}
          photoUrl={null}
          types={types}
          makers={makers}
          saveLabel={last ? 'Save' : 'Save and next'}
          onClose={onClose}
          onSave={(saved) => {
            // The next ones are usually the same make: they start with its maker and model.
            const rest = keys.slice(at + 1)
            const next = put(lines, saved, line).map((l) =>
              rest.includes(l.key)
                ? {
                    ...l,
                    manufacturerId: l.manufacturerId ?? saved.manufacturerId,
                    model: l.model ?? saved.model,
                  }
                : l,
            )
            onDone(next, last ? undefined : { dialog: { type: 'queue', keys, at: at + 1 } })
          }}
        />
      )
    }

    case 'asset': {
      const { row, asset, room } = state
      const start: Line =
        row?.line && row.line.kind !== 'retire_asset'
          ? row.line
          : row
            ? assetLine(asset!, room, key, makers)
            : placedIn(emptyLine('add_asset', key), room)
      // The line's own saved photo first; an edit that still keeps the asset's photo shows the asset's current one.
      const kept = start.kind === 'edit_asset' ? asset?.info : undefined
      const keptUrl = kept && start.photo && start.photo === kept.photoPath ? kept.photoUrl : null
      return (
        <AssetDialog
          title={row ? `Edit ${row.name}` : 'New asset'}
          line={start}
          photoUrl={start.photoUrl ?? keptUrl}
          types={types}
          makers={makers}
          onClose={onClose}
          onSave={(line) =>
            onDone(
              put(lines, line, row?.line),
              row ? undefined : { select: { level: 'asset', ref: line.key, room } },
            )
          }
        />
      )
    }

    case 'place': {
      const { level, row, area } = state
      const start = row
        ? placeLine(level, row, tree, key)
        : level === 'building'
          ? emptyLine('add_building', key)
          : placedIn(emptyLine(ADD_KIND[level], key), selected!)
      const noun = area ? 'area' : NOUN[level]
      return (
        <PlaceDialog
          level={level}
          title={row ? `Edit ${row.name}` : `New ${noun}`}
          line={start}
          area={area}
          elevators={area && elevatorType !== undefined}
          // The building itself is a line too.
          freeFloors={level === 'building' && !row ? free - 1 : null}
          onClose={onClose}
          onSave={(line, { elevators, floors }) => {
            const next = put(lines, line, row?.line)
            if (row) return onDone(next)
            if (elevators > 0) return onDone(...withElevators(next, line.key, elevators))
            // A new building comes with its floors.
            onDone(withNew(next, floors, 'add_floor', line.key), {
              select: { level, ref: line.key, room: null },
            })
          }}
        />
      )
    }
  }
}

/** The line that edits a building, floor or room: its own one, or a fresh one with the values as they are now. */
function placeLine(level: Node['level'], row: Row, tree: BuildingNode[], key: string): Line {
  if (row.line && row.line.kind !== DELETE_KIND[level]) return row.line
  const floors = tree.flatMap((b) => b.floors)
  if (level === 'building')
    return {
      ...emptyLine('edit_building', key),
      ...buildingStart(tree, row.id!, row.name, row.sub),
    }
  if (level === 'floor') {
    const floor = floors.find((f) => f.id === row.id)
    return {
      ...emptyLine('rename_floor', key),
      floorId: row.id,
      name: floor?.floorNumber ?? row.name.replace(/^Floor /, ''),
      photo: floor?.planPath ?? null,
    }
  }
  const room = floors.flatMap((f) => f.rooms).find((r) => r.id === row.id)
  return {
    ...emptyLine('rename_room', key),
    roomId: row.id,
    name: row.name,
    roomKind: room?.kind ?? 'leased',
    areaM2: room?.areaM2 ?? null,
  }
}

/** Adds one new floor or leased room per name to a place. */
function withNew(
  lines: Line[],
  names: string[],
  kind: 'add_floor' | 'add_room',
  parent: string,
): Line[] {
  const next = [...lines]
  let n = Number(nextKey(lines).slice(1))
  for (const name of names) {
    const line = placedIn(emptyLine(kind, `n${n++}`), parent)
    next.push({ ...line, name, ...(line.kind === 'add_room' && { roomKind: 'leased' as const }) })
  }
  return next
}

/** The type new elevators get: the passenger elevator when there is one. */
function pickElevator(types: AssetTypeOption[]) {
  const lifts = types.filter(
    (t) => t.tracking === 'item' && /elevator|\blift\b/i.test(`${t.categoryName} ${t.name}`),
  )
  return lifts.find((t) => /passenger/i.test(t.name)) ?? lifts[0]
}
