import { useState, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import type { BuildingNode } from '@/features/facilities'
import {
  Badge,
  Button,
  ConfirmDialog,
  Dialog,
  DialogActions,
  EmptyBlock,
  ErrorBlock,
  Icon,
  type IconName,
  LoadingBlock,
  SearchInput,
  Select,
  TextField,
} from '@/shared/ui'
import { formatAssetCode } from '@/shared/utils/asset-code'
import { cn } from '@/shared/utils/cn'
import { formatDate } from '@/shared/utils/format'
import { useRoomAssets } from '../hooks'
import {
  RoomKindLegend,
  TreeDot,
  TreePill,
  TreeTile,
} from '@/features/facilities/components/TreeLook'
import { AssetDialog } from './AssetDialog'
import {
  assetRows,
  buildingRows,
  dirtyRefs,
  emptyLine,
  floorRows,
  indexTree,
  nextKey,
  parentRef,
  placedIn,
  placeLabel,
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
  type RoomKind,
} from '../types'

type Level = 'building' | 'floor' | 'room' | 'asset'
/** Read when a dialog opens, so a page left open over New Year still allows the new year. */
const thisYear = () => new Date().getFullYear()
const NOUN: Record<Level, string> = {
  building: 'building',
  floor: 'floor',
  room: 'room',
  asset: 'asset',
}

/**
 * The building tree with a change list laid over it (meeting note 18/11, tree version 24/11): buildings, then the floors
 * of one, its rooms, then the assets of a room. The level is in the URL (?building=b1&floor=f3&room=n4). New, edited,
 * deleted and moved things are marked where they are; a red dot shows a change somewhere below. With onChange the staff
 * edit it (each edit changes the lines); without, it is the manager's read-only view.
 */
export function ChangeTree({
  tree,
  lines,
  onChange,
  types,
  makers,
}: {
  tree: BuildingNode[]
  lines: Line[]
  onChange?: (lines: Line[]) => void
  types: AssetTypeOption[]
  makers: ManufacturerOption[]
}) {
  const [params, setParams] = useSearchParams()
  const [search, setSearch] = useState('')
  const [dialog, setDialog] = useState<DialogState | null>(null)
  // Meeting note 01/12: an asset on the tree opens its details (now, and after approval).
  const [info, setInfo] = useState<Row | null>(null)
  const index = indexTree(tree)
  const dirty = dirtyRefs(lines, index)
  const editable = onChange !== undefined

  const buildingRef = params.get('building')
  const roomRef = params.get('room')
  // Opened from an asset (building + room only): the floor comes from the tree.
  const floorRef =
    params.get('floor') ??
    (roomRef && !roomRef.startsWith('n') ? (index.parent.get(roomRef) ?? null) : null)
  const level: Level = roomRef ? 'asset' : floorRef ? 'room' : buildingRef ? 'floor' : 'building'
  const roomId = roomRef && !roomRef.startsWith('n') ? Number(roomRef.slice(1)) : null
  const roomAssets = useRoomAssets(level === 'asset' ? roomId : null)

  const go = (next: { building?: string; floor?: string; room?: string }) => {
    const p = new URLSearchParams(params)
    for (const key of ['building', 'floor', 'room'] as const) {
      if (next[key]) p.set(key, next[key]!)
      else p.delete(key)
    }
    setSearch('')
    setParams(p, { replace: false })
  }

  const rows: Row[] =
    level === 'building'
      ? buildingRows(tree, lines, dirty)
      : level === 'floor'
        ? floorRows(tree, buildingRef!, lines, dirty)
        : level === 'room'
          ? roomRows(tree, floorRef!, lines, dirty)
          : assetRows(roomRef!, roomAssets.data ?? [], lines, index)
  const words = search.trim().toLowerCase()
  const shown = rows.filter((r) => !words || r.name.toLowerCase().includes(words))

  // The place on screen is itself marked deleted: nothing new goes in it.
  const here =
    level === 'building'
      ? null
      : level === 'floor'
        ? buildingRef
        : level === 'room'
          ? floorRef
          : roomRef
  const hereDeleted =
    here !== null &&
    lines.some(
      (l) =>
        (l.kind === 'delete_building' && `b${l.buildingId}` === here) ||
        (l.kind === 'delete_floor' && `f${l.floorId}` === here) ||
        (l.kind === 'delete_room' && `r${l.roomId}` === here),
    )

  const crumbs = [
    { label: 'Buildings', to: {} },
    buildingRef && { label: placeLabel(buildingRef, lines, index), to: { building: buildingRef } },
    floorRef && {
      label: placeLabel(floorRef, lines, index).split(' · ').pop()!,
      to: { building: buildingRef!, floor: floorRef },
    },
    roomRef && { label: placeLabel(roomRef, lines, index).split(' · ').pop()!, to: null },
  ].filter(Boolean) as { label: string; to: Parameters<typeof go>[0] | null }[]

  const change = (next: Line[]) => onChange?.(next)

  return (
    <div className="flex flex-col gap-4">
      <nav aria-label="Location" className="flex flex-wrap items-center gap-1 text-sm">
        {crumbs.map((c, i) => (
          <span key={i} className="flex items-center gap-1">
            {i > 0 && <Icon name="back" className="text-muted size-3.5 rotate-180" />}
            {c.to ? (
              <button
                type="button"
                onClick={() => go(c.to!)}
                className="text-muted hover:text-ink underline-offset-2 hover:underline"
              >
                {c.label}
              </button>
            ) : (
              <span className="font-medium">{c.label}</span>
            )}
          </span>
        ))}
      </nav>

      <div className="flex flex-wrap items-center gap-2">
        <SearchInput
          label={`Search ${NOUN[level]}s`}
          placeholder={`Search ${NOUN[level]}s`}
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        {editable && !hereDeleted && (
          <Button variant="secondary" onClick={() => setDialog({ type: 'add', level })}>
            <Icon name="plus" className="size-4" />
            New {NOUN[level]}
          </Button>
        )}
      </div>

      {level === 'room' && <RoomKindLegend />}

      {level === 'asset' && roomAssets.isPending && roomId !== null ? (
        <LoadingBlock rows={3} />
      ) : level === 'asset' && roomAssets.error ? (
        <ErrorBlock
          what="the assets"
          message={roomAssets.error.message}
          onRetry={() => void roomAssets.refetch()}
        />
      ) : shown.length === 0 ? (
        <EmptyBlock>
          {rows.length === 0 ? `No ${NOUN[level]} here yet.` : 'Nothing matches.'}
        </EmptyBlock>
      ) : (
        (() => {
          const rowProps = (row: Row) => ({
            row,
            level,
            onOpen:
              level === 'asset'
                ? () => setInfo(row)
                : () =>
                    go(
                      level === 'building'
                        ? { building: row.ref }
                        : level === 'floor'
                          ? { building: buildingRef!, floor: row.ref }
                          : { building: buildingRef!, floor: floorRef!, room: row.ref },
                    ),
            actions: editable && (
              <RowActions
                row={row}
                level={level}
                onEdit={() => setDialog({ type: 'edit', level, row })}
                onMove={() => setDialog({ type: 'move', row })}
                onDelete={() => setDialog({ type: 'delete', level, row })}
                onUndo={() => change(withoutLine(lines, row.line!.key))}
              />
            ),
          })
          return level === 'asset' ? (
            <AssetGroups
              key={roomRef}
              rows={shown}
              roomAssets={roomAssets.data ?? []}
              types={types}
              searching={words !== ''}
              renderRow={(row) => <TreeRow key={row.ref} {...rowProps(row)} />}
            />
          ) : (
            <ul className="border-border bg-surface rounded-card flex flex-col overflow-hidden border">
              {shown.map((row) => (
                <TreeRow key={row.ref} {...rowProps(row)} />
              ))}
            </ul>
          )
        })()
      )}

      {info && (
        <AssetInfoDialog
          row={info}
          asset={(roomAssets.data ?? []).find((a) => a.id === info.id) ?? null}
          types={types}
          makers={makers}
          onClose={() => setInfo(null)}
        />
      )}

      {dialog && editable && (
        <ChangeDialog
          state={dialog}
          lines={lines}
          tree={tree}
          index={index}
          parent={here}
          roomAssets={roomAssets.data ?? []}
          types={types}
          makers={makers}
          onClose={() => setDialog(null)}
          onDone={(next) => {
            change(next)
            setDialog(null)
          }}
        />
      )}
    </div>
  )
}

/** One asset of the tree: what it is now and what the change list does to it. */
function AssetInfoDialog({
  row,
  asset,
  types,
  makers,
  onClose,
}: {
  row: Row
  asset: RoomAsset | null
  types: AssetTypeOption[]
  makers: ManufacturerOption[]
  onClose: () => void
}) {
  const line = row.line
  const changes = line && (line.kind === 'add_asset' || line.kind === 'edit_asset')
  // A read-only page has no option lists: the names saved with the line are used.
  const typeOf = (l: Line) => {
    const t = types.find((x) => x.id === l.typeId)
    return t ? `${t.categoryName} · ${t.name}` : (l.typeName ?? '—')
  }
  const makerOf = (l: Line) =>
    makers.find((m) => m.id === l.manufacturerId)?.name ?? l.manufacturerName ?? 'Unknown'
  return (
    <Dialog
      open
      onClose={onClose}
      title={row.name}
      description={row.id ? formatAssetCode(row.id) : 'New asset, gets its code when approved'}
    >
      <div className="flex flex-col gap-4 text-sm">
        {row.mark && (
          <div className="flex flex-wrap items-center gap-2">
            <Badge tone={MARKS[row.mark].tone}>{MARKS[row.mark].label}</Badge>
            {row.note && <span className="text-muted">{row.note}</span>}
          </div>
        )}
        <div className={cn('grid gap-4', asset && changes && 'sm:grid-cols-2')}>
          {asset && (
            <InfoList
              title={changes ? 'Now' : 'Asset'}
              rows={[
                ['Name', asset.name],
                ['Type', asset.typeName],
                ['Manufacturer', asset.manufacturerName ?? 'Unknown'],
                ['Copyrighted', asset.hasCopyright ? 'Yes' : 'No'],
                ['Warranty until', formatDate(asset.warrantyEndDate)],
                ...detailRows(asset.quantity, asset.info),
                ['Open cases', String(asset.openCases)],
              ]}
            />
          )}
          {changes && line && (
            <InfoList
              title="After approval"
              rows={[
                ['Name', line.name ?? '—'],
                ['Type', typeOf(line)],
                ['Manufacturer', makerOf(line)],
                ['Copyrighted', line.hasCopyright ? 'Yes' : 'No'],
                ['Warranty until', formatDate(line.warrantyEndDate)],
                ...detailRows(line.quantity ?? 1, {
                  serialNumber: line.serialNumber ?? null,
                  model: line.model ?? null,
                  yearMade: line.yearMade ?? null,
                  installDate: line.installDate ?? null,
                  specs: line.specs ?? [],
                }),
              ]}
            />
          )}
        </div>
        {asset?.info?.photoUrl && (
          <img
            src={asset.info.photoUrl}
            alt={`Photo of ${asset.name}`}
            className="border-rule max-h-48 self-start rounded-lg border object-cover"
          />
        )}
        {row.problem && <p className="text-negative">{row.problem}</p>}
        <DialogActions>
          <Button variant="ghost" onClick={onClose}>
            Close
          </Button>
        </DialogActions>
      </div>
    </Dialog>
  )
}

/** Council 21/12: the asset's own details, only those filled in (a lot shows its quantity). */
function detailRows(
  quantity: number,
  info: Pick<AssetInfo, 'serialNumber' | 'model' | 'yearMade' | 'installDate' | 'specs'> | null,
): [string, string][] {
  const rows: [string, string | null | undefined][] = [
    ['Quantity', quantity > 1 ? `${quantity} (one lot)` : null],
    ['Model', info?.model],
    ['Serial number', info?.serialNumber],
    ['Year made', info?.yearMade ? String(info.yearMade) : null],
    ['Installed on', info?.installDate ? formatDate(info.installDate) : null],
    ...(info?.specs ?? []).map((s): [string, string] => [s.name, s.value]),
  ]
  return rows.filter((r): r is [string, string] => !!r[1])
}

function InfoList({ title, rows }: { title: string; rows: [string, string][] }) {
  return (
    <div>
      <div className="text-muted mb-2 text-xs">{title}</div>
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

/** Council 21/12 (Leader picked look E): an icon tile, the name, a few icon + number pills, no line of text. */
function TreeRow({
  row,
  level,
  onOpen,
  actions,
}: {
  row: Row
  level: Level
  onOpen?: () => void
  actions: ReactNode
}) {
  const deleted = row.mark === 'deleted'
  const asset = level === 'asset'
  return (
    <li className="border-rule flex items-center gap-2 border-b px-4 py-2 last:border-0">
      <button
        type="button"
        onClick={onOpen}
        className="group flex min-h-12 min-w-0 flex-1 items-center gap-3 text-left"
      >
        {asset ? (
          <TreeDot
            tone={row.alert ? 'alert' : 'ok'}
            label={row.alert ? 'Open case' : 'In service'}
          />
        ) : (
          <TreeTile
            level={level === 'floor' ? 'floor' : level === 'building' ? 'building' : 'room'}
            kind={row.kind}
          />
        )}
        <span className="flex min-w-0 flex-1 flex-col gap-0.5">
          <span className="flex min-w-0 items-center gap-2">
            <span
              className={cn(
                'text-ink truncate font-medium underline-offset-2 group-hover:underline',
                deleted && 'line-through',
              )}
            >
              {row.name}
            </span>
            {row.mark && <Badge tone={MARKS[row.mark].tone}>{MARKS[row.mark].label}</Badge>}
            {row.dirty && !row.mark && <TreeDot tone="change" label="Something inside changes" />}
            {!asset && row.alert && <TreeDot tone="alert" label="Open case inside" />}
          </span>
          {row.note && <span className="text-muted text-[13px]">{row.note}</span>}
          {row.problem && <span className="text-negative text-[13px]">{row.problem}</span>}
        </span>
        {asset && (row.quantity ?? 1) > 1 && (
          <span
            title="Lot"
            className="bg-pill-accent-bg text-pill-accent-ink flex h-6 flex-none items-center rounded-full px-2 text-xs font-semibold tabular-nums"
          >
            ×{row.quantity}
          </span>
        )}
        {row.stats?.map((st) => (
          <TreePill key={st.label} icon={st.icon} value={st.value} label={st.label} />
        ))}
        {!asset && <Icon name="chevron" className="text-muted size-4" />}
      </button>
      {actions}
    </li>
  )
}

/**
 * The assets of a room grouped by type (council 21/12): a room with many assets stays short. A group shows 3, then
 * "+N more"; a big room opens only the groups with something to see (an open case, a change).
 */
function AssetGroups({
  rows,
  roomAssets,
  types,
  searching,
  renderRow,
}: {
  rows: Row[]
  roomAssets: RoomAsset[]
  types: AssetTypeOption[]
  searching: boolean
  renderRow: (row: Row) => ReactNode
}) {
  const [open, setOpen] = useState<Record<string, boolean>>({})
  const [more, setMore] = useState<Record<string, boolean>>({})
  const typeOf = (row: Row) => {
    const a = row.id !== null ? roomAssets.find((x) => x.id === row.id) : undefined
    const t = types.find((x) => x.id === row.typeId)
    return {
      name: t?.name ?? row.line?.typeName ?? a?.typeName ?? 'Other',
      category: t?.categoryName ?? a?.categoryName ?? '',
    }
  }
  const groups: { name: string; icon: IconName; rows: Row[] }[] = []
  for (const row of rows) {
    const t = typeOf(row)
    const g = groups.find((x) => x.name === t.name)
    if (g) g.rows.push(row)
    else groups.push({ name: t.name, icon: assetIcon(`${t.category} ${t.name}`), rows: [row] })
  }
  const small = rows.length <= 8
  return (
    <div className="flex flex-col gap-2">
      {groups.map((g) => {
        const busy = g.rows.some((r) => r.alert || r.mark || r.problem)
        const isOpen = searching || (open[g.name] ?? (small || busy))
        const full = more[g.name] ?? false
        const shownRows = full || searching ? g.rows : g.rows.slice(0, 3)
        return (
          <section
            key={g.name}
            className="border-border bg-surface rounded-card overflow-hidden border"
          >
            <button
              type="button"
              aria-expanded={isOpen}
              onClick={() => setOpen((o) => ({ ...o, [g.name]: !isOpen }))}
              className="flex min-h-14 w-full items-center gap-3 px-4 py-2 text-left"
            >
              <TreeTile icon={g.icon} />
              <span className="text-ink min-w-0 flex-1 truncate font-medium">{g.name}</span>
              {g.rows.some((r) => r.alert) && <TreeDot tone="alert" label="Open case inside" />}
              <TreePill icon="box" value={g.rows.length} label="Assets" />
              <Icon
                name="chevron"
                className={cn('text-muted size-4 transition-transform', isOpen && 'rotate-90')}
              />
            </button>
            {isOpen && (
              <>
                <ul className="border-rule flex flex-col border-t pl-9">
                  {shownRows.map(renderRow)}
                </ul>
                {!searching && g.rows.length > 3 && (
                  <button
                    type="button"
                    onClick={() => setMore((m) => ({ ...m, [g.name]: !full }))}
                    className="text-accent-ink min-h-10 w-full px-4 pb-2 pl-13 text-left text-sm font-semibold"
                  >
                    {full ? 'Less' : `+${g.rows.length - 3} more`}
                  </button>
                )}
              </>
            )}
          </section>
        )
      })}
    </div>
  )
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

function RowActions({
  row,
  level,
  onEdit,
  onMove,
  onDelete,
  onUndo,
}: {
  row: Row
  level: Level
  onEdit: () => void
  onMove: () => void
  onDelete: () => void
  onUndo: () => void
}) {
  const deleted = row.mark === 'deleted'
  // A new one is removed with its line; a changed one gets its line undone.
  const undoable = row.line !== null && row.mark !== 'new'
  const edit = level === 'floor' || level === 'room' ? 'Rename' : 'Edit'
  return (
    <div className="flex flex-none items-center">
      {!deleted && <IconAction icon="compose" label={`${edit} ${row.name}`} onClick={onEdit} />}
      {level === 'asset' && !deleted && (
        <IconAction icon="swap" label={`Move ${row.name}`} onClick={onMove} />
      )}
      {undoable ? (
        <IconAction icon="back" label={`Undo the change to ${row.name}`} onClick={onUndo} />
      ) : (
        <IconAction
          icon="close"
          danger
          label={`${row.mark === 'new' ? 'Remove' : 'Delete'} ${row.name}`}
          onClick={onDelete}
        />
      )}
    </div>
  )
}

function IconAction({
  icon,
  label,
  onClick,
  danger,
}: {
  icon: IconName
  label: string
  onClick: () => void
  danger?: boolean
}) {
  return (
    <button
      type="button"
      aria-label={label}
      title={label}
      onClick={onClick}
      className={cn(
        'text-muted hover:bg-active flex size-10 items-center justify-center rounded-lg',
        danger ? 'hover:text-negative' : 'hover:text-ink',
      )}
    >
      <Icon name={icon} className="size-4.5" />
    </button>
  )
}

type DialogState =
  | { type: 'add'; level: Level }
  | { type: 'edit'; level: Level; row: Row }
  | { type: 'move'; row: Row }
  | { type: 'delete'; level: Level; row: Row }

const DELETE_KIND = {
  building: 'delete_building',
  floor: 'delete_floor',
  room: 'delete_room',
  asset: 'retire_asset',
} as const
const EDIT_KIND = {
  building: 'edit_building',
  floor: 'rename_floor',
  room: 'rename_room',
  asset: 'edit_asset',
} as const
const ADD_KIND = {
  building: 'add_building',
  floor: 'add_floor',
  room: 'add_room',
  asset: 'add_asset',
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
      yearMade: a.info?.yearMade ?? null,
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

function ChangeDialog({
  state,
  lines,
  tree,
  index,
  parent,
  roomAssets,
  types,
  makers,
  onClose,
  onDone,
}: {
  state: DialogState
  lines: Line[]
  tree: BuildingNode[]
  index: TreeIndex
  /** The place on screen (null on the building list). */
  parent: string | null
  roomAssets: RoomAsset[]
  types: AssetTypeOption[]
  makers: ManufacturerOption[]
  onClose: () => void
  onDone: (lines: Line[]) => void
}) {
  const key = nextKey(lines)

  if (state.type === 'delete') {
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
          const target =
            level === 'building'
              ? { buildingId: row.id }
              : level === 'floor'
                ? { floorId: row.id }
                : level === 'room'
                  ? { roomId: row.id }
                  : { assetId: row.id }
          onDone(put(lines, { ...emptyLine(DELETE_KIND[level], key), ...target }, row.line))
        }}
      />
    )
  }

  if (state.type === 'move') {
    const { row } = state
    const base =
      row.line ??
      assetLine(
        roomAssets.find((a) => a.id === row.id)!,
        parent!,
        key,
        makers,
      )
    return (
      <MoveDialog
        tree={tree}
        lines={lines}
        index={index}
        current={parentRef(base)}
        name={row.name}
        onClose={onClose}
        onMove={(room) => onDone(put(lines, placedIn(base, room), row.line))}
      />
    )
  }

  const { level } = state
  const row = state.type === 'edit' ? state.row : null
  // The line the dialog fills: the row's own line (a new one, or an earlier edit), or a fresh one.
  const start: Line =
    row?.line && row.line.kind !== 'retire_asset'
      ? row.line
      : row
        ? level === 'asset'
          ? assetLine(
              roomAssets.find((a) => a.id === row.id)!,
              parent!,
              key,
              makers,
            )
          : {
              ...emptyLine(EDIT_KIND[level], key),
              ...(level === 'building'
                ? buildingStart(tree, row.id!, row.name, row.sub)
                : level === 'floor'
                  ? { floorId: row.id, name: row.name.replace(/^Floor /, '') }
                  : {
                      roomId: row.id,
                      name: row.name,
                      roomKind:
                        tree
                          .flatMap((b) => b.floors.flatMap((f) => f.rooms))
                          .find((r) => r.id === row.id)?.kind ?? 'leased',
                    }),
            }
        : level === 'building'
          ? emptyLine(ADD_KIND.building, key)
          : placedIn(emptyLine(ADD_KIND[level], key), parent!)

  // The line's own saved photo first; an edit that still keeps the asset's photo shows the asset's current one.
  const keptAsset =
    start.kind === 'edit_asset' ? roomAssets.find((a) => a.id === start.assetId)?.info : undefined
  const assetPhotoUrl = (l: Line) =>
    keptAsset && l.photo && l.photo === keptAsset.photoPath ? keptAsset.photoUrl : null

  return level === 'asset' ? (
    <AssetDialog
      title={row ? `Edit ${row.name}` : 'New asset'}
      line={start}
      photoUrl={start.photoUrl ?? assetPhotoUrl(start)}
      types={types}
      makers={makers}
      onClose={onClose}
      onSave={(line) => onDone(put(lines, line, row?.line))}
    />
  ) : (
    <PlaceDialog
      level={level}
      title={row ? `${level === 'building' ? 'Edit' : 'Rename'} ${row.name}` : `New ${NOUN[level]}`}
      line={start}
      onClose={onClose}
      onSave={(line) => onDone(put(lines, line, row?.line))}
    />
  )
}

function PlaceDialog({
  level,
  title,
  line,
  onClose,
  onSave,
}: {
  level: Level
  title: string
  line: Line
  onClose: () => void
  onSave: (line: Line) => void
}) {
  const [name, setName] = useState(line.name ?? '')
  const [address, setAddress] = useState(line.address ?? '')
  const [kind, setKind] = useState<RoomKind>(line.roomKind ?? 'leased')
  const [area, setArea] = useState(line.areaM2 != null ? String(line.areaM2) : '')
  const [basements, setBasements] = useState(
    line.basementFloors != null ? String(line.basementFloors) : '',
  )
  const [stairs, setStairs] = useState(line.stairCount != null ? String(line.stairCount) : '')
  const [inUse, setInUse] = useState(line.yearInUse != null ? String(line.yearInUse) : '')
  const year = thisYear()
  const num = (s: string) => (s.trim() === '' ? null : Number(s.replace(',', '.')))
  // Digits with at most one decimal mark and 2 decimals: "12,500" or "12.500" is not read as 12.5.
  const decimal = (s: string) =>
    s.trim() === '' ? null : /^\d+([.,]\d{1,2})?$/.test(s.trim()) ? num(s.trim()) : NaN
  const outOf = (v: number | null, min: number, max: number, whole = true) =>
    v !== null && (Number.isNaN(v) || v < min || v > max || (whole && !Number.isInteger(v)))
  // Mirrors backend FacilityRules (council 21/12).
  const specErrors = {
    area: Number.isNaN(decimal(area))
      ? 'Digits only, e.g. 12500 or 12500.5'
      : outOf(decimal(area), 1, 1_000_000, false)
        ? 'From 1 to 1,000,000 m².'
        : null,
    basements: outOf(num(basements), 0, 10) ? 'A whole number from 0 to 10.' : null,
    stairs: outOf(num(stairs), 0, 50) ? 'A whole number from 0 to 50.' : null,
    inUse: outOf(num(inUse), 1900, year) ? `A year from 1900 to ${year}.` : null,
  }
  const addressError = address.trim().length > 200 ? 'At most 200 characters.' : null
  const value = name.trim()
  const error =
    level === 'floor'
      ? /^[A-Za-z0-9]{1,10}$/.test(value)
        ? null
        : 'Letters and digits, e.g. G, B1, 12.'
      : level === 'building'
        ? value.length >= 2 && value.length <= 100
          ? null
          : '2 to 100 characters.'
        : value.length >= 1 && value.length <= 50
          ? null
          : '1 to 50 characters.'
  const [tried, setTried] = useState(false)
  return (
    <Dialog open onClose={onClose} title={title}>
      <form
        noValidate
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault()
          setTried(true)
          if (
            error ||
            (level === 'building' && (addressError || Object.values(specErrors).some(Boolean)))
          )
            return
          onSave({
            ...line,
            name: value,
            address: address.trim() || null,
            ...(level === 'building' && {
              areaM2: decimal(area),
              basementFloors: num(basements),
              stairCount: num(stairs),
              yearInUse: num(inUse),
            }),
            ...(level === 'room' && { roomKind: kind }),
          })
        }}
      >
        <TextField
          label={
            level === 'floor' ? 'Floor number' : level === 'room' ? 'Room number or name' : 'Name'
          }
          hint={
            level === 'floor'
              ? 'G for ground, B1 for the first basement, then 1, 2, 3…'
              : level === 'room'
                ? 'e.g. 503, Lobby or Restroom G'
                : undefined
          }
          value={name}
          error={tried ? (error ?? undefined) : undefined}
          onChange={(e) => setName(e.target.value)}
        />
        {level === 'building' && (
          <TextField
            label="Address"
            hint="Optional"
            value={address}
            error={tried ? (addressError ?? undefined) : undefined}
            onChange={(e) => setAddress(e.target.value)}
          />
        )}
        {level === 'building' && (
          <div className="grid gap-4 sm:grid-cols-2">
            <TextField
              label="Area (m²)"
              inputMode="decimal"
              hint="Optional"
              value={area}
              error={tried ? (specErrors.area ?? undefined) : undefined}
              onChange={(e) => setArea(e.target.value)}
            />
            <TextField
              label="In use since (year)"
              inputMode="numeric"
              hint="Optional"
              value={inUse}
              error={tried ? (specErrors.inUse ?? undefined) : undefined}
              onChange={(e) => setInUse(e.target.value)}
            />
            <TextField
              label="Basement floors"
              inputMode="numeric"
              hint="Optional"
              value={basements}
              error={tried ? (specErrors.basements ?? undefined) : undefined}
              onChange={(e) => setBasements(e.target.value)}
            />
            <TextField
              label="Stairs"
              inputMode="numeric"
              hint="Optional. Floors, rooms and lifts are counted for you."
              value={stairs}
              error={tried ? (specErrors.stairs ?? undefined) : undefined}
              onChange={(e) => setStairs(e.target.value)}
            />
          </div>
        )}
        {level === 'room' && (
          <Select
            label="Kind of room"
            hint="Common areas (lobby, corridor, restroom) and technical rooms hold the assets outside leased rooms."
            value={kind}
            onChange={(e) => setKind(e.target.value as RoomKind)}
          >
            {(Object.keys(ROOM_KIND_LABELS) as RoomKind[]).map((k) => (
              <option key={k} value={k}>
                {ROOM_KIND_LABELS[k]}
              </option>
            ))}
          </Select>
        )}
        <DialogActions>
          <Button variant="ghost" onClick={onClose}>
            Back
          </Button>
          <Button type="submit" variant="primary">
            Save
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  )
}

/** Chooses another room (existing or new in this list) for an asset: building, then floor, then room. */
function MoveDialog({
  tree,
  lines,
  index,
  current,
  name,
  onClose,
  onMove,
}: {
  tree: BuildingNode[]
  lines: Line[]
  index: TreeIndex
  current: string | null
  name: string
  onClose: () => void
  onMove: (roomRef: string) => void
}) {
  const none = new Set<string>()
  const usable = (rows: Row[]) => rows.filter((r) => r.mark !== 'deleted')
  const [building, setBuilding] = useState('')
  const [floor, setFloor] = useState('')
  const [room, setRoom] = useState('')
  const buildings = usable(buildingRows(tree, lines, none))
  const floors = building ? usable(floorRows(tree, building, lines, none)) : []
  const rooms = floor
    ? usable(roomRows(tree, floor, lines, none)).filter((r) => r.ref !== current)
    : []
  return (
    <Dialog
      open
      onClose={onClose}
      title={`Move ${name}`}
      description={current ? `Now in ${placeLabel(current, lines, index)}.` : undefined}
    >
      <div className="flex flex-col gap-4">
        <Select
          label="Building"
          placeholder="Choose…"
          value={building}
          onChange={(e) => (setBuilding(e.target.value), setFloor(''), setRoom(''))}
        >
          {buildings.map((b) => (
            <option key={b.ref} value={b.ref}>
              {b.name}
            </option>
          ))}
        </Select>
        <Select
          label="Floor"
          placeholder="Choose…"
          value={floor}
          disabled={!building}
          onChange={(e) => (setFloor(e.target.value), setRoom(''))}
        >
          {floors.map((f) => (
            <option key={f.ref} value={f.ref}>
              {f.name}
            </option>
          ))}
        </Select>
        <Select
          label="Room"
          placeholder="Choose…"
          value={room}
          disabled={!floor}
          onChange={(e) => setRoom(e.target.value)}
        >
          {rooms.map((r) => (
            <option key={r.ref} value={r.ref}>
              {r.name}
            </option>
          ))}
        </Select>
        <DialogActions>
          <Button variant="ghost" onClick={onClose}>
            Back
          </Button>
          <Button variant="primary" disabled={!room} onClick={() => onMove(room)}>
            Move here
          </Button>
        </DialogActions>
      </div>
    </Dialog>
  )
}
