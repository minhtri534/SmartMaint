import { useState, type FormEvent, type ReactNode } from 'react'
import { PhotoPicker } from '@/features/cases/components/PhotoPicker'
import type { BuildingNode } from '@/features/facilities'
import { Button, Dialog, DialogActions, Select, TextField } from '@/shared/ui'
import {
  buildingRows,
  floorNames,
  floorRows,
  MAX_LINES,
  namesInShort,
  placeLabel,
  roomNames,
  roomRows,
  type Line,
  type Row,
  type TreeIndex,
} from '../tree'
import { ROOM_KIND_LABELS, type RoomKind } from '../types'

export type Level = 'building' | 'floor' | 'room' | 'asset'
/** Read when a dialog opens, so a page left open over New Year still allows the new year. */
const thisYear = () => new Date().getFullYear()
const MAX_ELEVATORS = 30
/** A floor plan is kept larger than a photo, so room numbers on it stay readable. */
const PLAN_SIDE = 2000

/** "" and anything that is not a whole number from min to max give null. */
const wholeIn = (s: string, min: number, max: number) => {
  const n = /^\d+$/.test(s.trim()) ? Number(s) : NaN
  return n >= min && n <= max ? n : null
}

/** What will be made, shown before it is. */
function NamesPreview({ names, tooMany }: { names: string[]; tooMany: boolean }) {
  return (
    <p className="bg-raised rounded-lg px-3 py-2.5 text-sm tabular-nums" aria-live="polite">
      {tooMany ? (
        <span className="text-negative">
          A request holds at most {MAX_LINES} changes. Send this one first.
        </span>
      ) : names.length > 0 ? (
        namesInShort(names)
      ) : (
        <span className="text-muted">Nothing new to add.</span>
      )}
    </p>
  )
}

function GenerateDialog({
  title,
  names,
  noun,
  tooMany,
  valid,
  children,
  onClose,
  onSave,
}: {
  title: string
  /** What will be made, shown before it is. */
  names: string[]
  noun: string
  tooMany: boolean
  valid: boolean
  children: ReactNode
  onClose: () => void
  onSave: () => void
}) {
  const submit = (e: FormEvent) => {
    e.preventDefault()
    if (valid && names.length > 0 && !tooMany) onSave()
  }
  return (
    <Dialog open onClose={onClose} title={title}>
      <form noValidate className="flex flex-col gap-4" onSubmit={submit}>
        {children}
        <NamesPreview names={names} tooMany={tooMany} />
        <DialogActions>
          <Button variant="ghost" onClick={onClose}>
            Skip
          </Button>
          <Button
            type="submit"
            variant="primary"
            disabled={!valid || names.length === 0 || tooMany}
          >
            Add {names.length || ''} {noun}
            {names.length === 1 ? '' : 's'}
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  )
}

/** Team note 23/12: type how many floors, the standard names are made (B2, B1, G, 1, 2…). */
export function FloorsDialog({
  building,
  basements: startBasements,
  taken,
  free,
  onClose,
  onSave,
}: {
  building: string
  basements: number
  taken: string[]
  /** How many more lines the request can hold. */
  free: number
  onClose: () => void
  onSave: (names: string[]) => void
}) {
  const [basements, setBasements] = useState(String(startBasements))
  const [floors, setFloors] = useState('')
  const b = wholeIn(basements || '0', 0, 10)
  const f = wholeIn(floors || '0', 0, 150)
  const has = new Set(taken.map((t) => t.toLowerCase()))
  const names =
    b === null || f === null ? [] : floorNames(b, f).filter((n) => !has.has(n.toLowerCase()))
  return (
    <GenerateDialog
      title={`Floors of ${building}`}
      names={names}
      noun="floor"
      tooMany={names.length > free}
      valid={b !== null && f !== null}
      onClose={onClose}
      onSave={() => onSave(names)}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <TextField
          label="Floors above ground"
          inputMode="numeric"
          hint="10 makes G and 1 to 9"
          value={floors}
          error={f === null ? 'A whole number from 0 to 150.' : undefined}
          onChange={(e) => setFloors(e.target.value)}
        />
        <TextField
          label="Basements"
          inputMode="numeric"
          hint="2 makes B1 and B2"
          value={basements}
          error={b === null ? 'A whole number from 0 to 10.' : undefined}
          onChange={(e) => setBasements(e.target.value)}
        />
      </div>
    </GenerateDialog>
  )
}

/** Team note 23/12: type how many rooms, the next free numbers are made (501, 502… or G01, B1-01…). */
export function RoomsDialog({
  floor,
  taken,
  free,
  onClose,
  onSave,
}: {
  /** The floor's number: "5", "G", "B1". */
  floor: string
  taken: string[]
  free: number
  onClose: () => void
  onSave: (names: string[]) => void
}) {
  const [rooms, setRooms] = useState('')
  const n = wholeIn(rooms, 1, 99)
  const names = n === null ? [] : roomNames(floor, n, taken)
  return (
    <GenerateDialog
      title={`Rooms of floor ${floor}`}
      names={names}
      noun="room"
      tooMany={names.length > free}
      valid={n !== null}
      onClose={onClose}
      onSave={() => onSave(names)}
    >
      <TextField
        label="How many rooms"
        inputMode="numeric"
        hint="Numbered for you. Each name can be changed later."
        value={rooms}
        error={rooms !== '' && n === null ? 'A whole number from 1 to 99.' : undefined}
        onChange={(e) => setRooms(e.target.value)}
      />
    </GenerateDialog>
  )
}

/** More elevators in a room or area that exists: the number, then a form for each. */
export function ElevatorsDialog({
  place,
  free,
  onClose,
  onSave,
}: {
  place: string
  free: number
  onClose: () => void
  onSave: (count: number) => void
}) {
  const [count, setCount] = useState('')
  const n = wholeIn(count, 1, MAX_ELEVATORS)
  return (
    <GenerateDialog
      title={`Elevators in ${place}`}
      names={Array.from({ length: n ?? 0 }, (_, i) => `Elevator ${i + 1}`)}
      noun="elevator"
      tooMany={(n ?? 0) > free}
      valid={n !== null}
      onClose={onClose}
      onSave={() => onSave(n!)}
    >
      <TextField
        label="How many elevators"
        inputMode="numeric"
        hint="Opens a form for each one."
        value={count}
        error={
          count !== '' && n === null ? `A whole number from 1 to ${MAX_ELEVATORS}.` : undefined
        }
        onChange={(e) => setCount(e.target.value)}
      />
    </GenerateDialog>
  )
}

/** Team note 23/12: the staff upload the floor plan image; it is shown once a manager approves it. */
export function FloorPlanDialog({
  floor,
  photo: startPhoto,
  photoUrl,
  onClose,
  onSave,
}: {
  floor: string
  photo: string | null
  photoUrl: string | null
  onClose: () => void
  onSave: (photo: string | null) => void
}) {
  const [photo, setPhoto] = useState(startPhoto)
  const fresh = photo?.startsWith('data:') ? photo : null
  return (
    <Dialog open onClose={onClose} title={`Floor plan of ${floor}`} wide>
      <PhotoPicker
        label="Image"
        max={1}
        maxSide={PLAN_SIDE}
        hint="A photo or scan of the plan, JPG or PNG."
        value={fresh ? [fresh] : []}
        onChange={(p) => setPhoto(p[0] ?? null)}
        saved={photo && !fresh && photoUrl ? [{ id: 0, url: photoUrl, caption: null }] : []}
        onRemoveSaved={() => setPhoto(null)}
      />
      {fresh && (
        <img
          src={fresh}
          alt={`Floor plan of ${floor}`}
          className="border-rule max-h-[50vh] w-full rounded-lg border object-contain"
        />
      )}
      <DialogActions>
        <Button variant="ghost" onClick={onClose}>
          Back
        </Button>
        <Button variant="primary" disabled={photo === startPhoto} onClick={() => onSave(photo)}>
          Save
        </Button>
      </DialogActions>
    </Dialog>
  )
}

/** One building, floor, room or area: its name and what is typed about it. */
export function PlaceDialog({
  level,
  title,
  line,
  area: isArea = false,
  elevators: canAddElevators = false,
  freeFloors = null,
  onClose,
  onSave,
}: {
  level: Level
  title: string
  line: Line
  /** A new common area or technical room (lobby, elevator shaft…): its name is typed by hand (team note 23/12). */
  area?: boolean
  /** Also asks how many elevators stand in the new area. */
  elevators?: boolean
  /** A new building also gets its floors here (Leader 28/12): how many the request can still hold. null = not asked. */
  freeFloors?: number | null
  onClose: () => void
  onSave: (line: Line, more: { elevators: number; floors: string[] }) => void
}) {
  const [name, setName] = useState(line.name ?? '')
  const [address, setAddress] = useState(line.address ?? '')
  const [kind, setKind] = useState<RoomKind>(line.roomKind ?? (isArea ? 'common' : 'leased'))
  const [elevators, setElevators] = useState('')
  const [area, setArea] = useState(line.areaM2 != null ? String(line.areaM2) : '')
  const [basements, setBasements] = useState(
    line.basementFloors != null ? String(line.basementFloors) : '',
  )
  const [floors, setFloors] = useState('')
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
  const above = wholeIn(floors || '0', 0, 150)
  const newFloors =
    freeFloors === null || above === null ? [] : floorNames(wholeIn(basements, 0, 10) ?? 0, above)
  const floorsError = freeFloors !== null && above === null ? 'A whole number from 0 to 150.' : null
  const tooManyFloors = freeFloors !== null && newFloors.length > freeFloors
  const elevatorError = outOf(num(elevators), 1, MAX_ELEVATORS)
    ? `A whole number from 1 to ${MAX_ELEVATORS}.`
    : null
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
            (level === 'building' &&
              (addressError ||
                floorsError ||
                tooManyFloors ||
                Object.values(specErrors).some(Boolean))) ||
            (level === 'room' && (specErrors.area || elevatorError))
          )
            return
          onSave(
            {
              ...line,
              name: value,
              address: address.trim() || null,
              ...(level === 'building' && {
                areaM2: decimal(area),
                basementFloors: num(basements),
                stairCount: num(stairs),
                yearInUse: num(inUse),
              }),
              ...(level === 'room' && { roomKind: kind, areaM2: decimal(area) }),
            },
            { elevators: num(elevators) ?? 0, floors: newFloors },
          )
        }}
      >
        <TextField
          label={
            level === 'floor'
              ? 'Floor number'
              : level === 'room' && !isArea
                ? 'Room number or name'
                : 'Name'
          }
          hint={
            level === 'floor'
              ? 'G for ground, B1 for the first basement, then 1, 2, 3…'
              : level === 'room'
                ? isArea
                  ? 'e.g. Elevator shaft, Lobby, Roof'
                  : 'e.g. 503'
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
            {freeFloors !== null && (
              <TextField
                label="Floors above ground"
                inputMode="numeric"
                hint="10 makes G and 1 to 9"
                value={floors}
                error={floorsError ?? undefined}
                onChange={(e) => setFloors(e.target.value)}
              />
            )}
            <TextField
              label="Basement floors"
              inputMode="numeric"
              hint={freeFloors === null ? 'Optional' : '2 makes B1 and B2'}
              value={basements}
              error={tried ? (specErrors.basements ?? undefined) : undefined}
              onChange={(e) => setBasements(e.target.value)}
            />
            <TextField
              label="Staircases"
              inputMode="numeric"
              hint={
                freeFloors === null
                  ? 'Optional. Floors, rooms and elevators are counted for you.'
                  : 'Optional'
              }
              value={stairs}
              error={tried ? (specErrors.stairs ?? undefined) : undefined}
              onChange={(e) => setStairs(e.target.value)}
            />
          </div>
        )}
        {newFloors.length > 0 && (
          <div className="flex flex-col gap-1.5">
            <span className="text-sm font-medium tabular-nums">
              {newFloors.length} new {newFloors.length === 1 ? 'floor' : 'floors'}
            </span>
            <NamesPreview names={newFloors} tooMany={tooManyFloors} />
          </div>
        )}
        {level === 'room' && (
          <div className="grid gap-4 sm:grid-cols-2">
            {/* A new room is a leased one; a new area is one of the other two kinds. */}
            {(isArea || line.kind === 'rename_room' || kind !== 'leased') && (
              <Select
                label="Kind"
                value={kind}
                onChange={(e) => setKind(e.target.value as RoomKind)}
              >
                {(Object.keys(ROOM_KIND_LABELS) as RoomKind[])
                  .filter((k) => !isArea || k !== 'leased')
                  .map((k) => (
                    <option key={k} value={k}>
                      {ROOM_KIND_LABELS[k]}
                    </option>
                  ))}
              </Select>
            )}
            <TextField
              label="Area (m²)"
              inputMode="decimal"
              hint="Optional"
              value={area}
              error={tried ? (specErrors.area ?? undefined) : undefined}
              onChange={(e) => setArea(e.target.value)}
            />
            {canAddElevators && (
              <TextField
                label="Elevators in it"
                inputMode="numeric"
                hint="Optional. Opens a form for each one."
                value={elevators}
                error={tried ? (elevatorError ?? undefined) : undefined}
                onChange={(e) => setElevators(e.target.value)}
              />
            )}
          </div>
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
export function MoveDialog({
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
