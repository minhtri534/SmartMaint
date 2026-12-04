import { useState } from 'react'
import { useFieldArray, useWatch, type UseFormReturn } from 'react-hook-form'
import {
  Button,
  ConfirmDialog,
  controlClass,
  Dialog,
  DialogActions,
  ErrorBlock,
  Icon,
  LoadingBlock,
  SearchInput,
  SearchSelect,
  Select,
  TextField,
} from '@/shared/ui'
import {
  locationKey,
  newRow,
  rowComplete,
  type AssetRowValues,
  type TriggerFormValues,
} from '../schemas'
import {
  FREQUENCY_LABELS,
  FREQUENCY_UNITS,
  URGENCY_LABELS,
  type AssetOption,
  type AssetTypeOption,
  type Checklist,
  type TechnicianOption,
} from '../types'

const URGENCIES = ['high', 'normal', 'low'] as const

type Assets = {
  data?: AssetOption[]
  isPending: boolean
  error: Error | null
  refetch: () => unknown
}

interface RowsProps {
  form: UseFormReturn<TriggerFormValues>
  technicians: TechnicianOption[]
  assets: Assets
  /** Assets already in another trigger of the plan: one asset, one trigger. */
  takenAssetIds?: number[]
  /** The plan's building, once another trigger has assets: one building per plan. */
  buildingId?: number
  /** The plan's dates (yyyy-MM-dd; end empty = no end): a new row starts and ends with the plan. */
  planStart: string
  planEnd: string
}

/**
 * The fields of one trigger (meeting note 01/12, decision 21): the maintenance of one asset type, chosen first (Review 2:
 * another type empties the asset rows): its checklist, urgency and hours, how often. Its asset rows are TriggerAssetRows (Leader 01/12, like UpKeep's "Assets & Locations":
 * each row is a location, an asset of it, a start and an end date, and the technician, which opens once the other four
 * are filled). Used by the new plan form (its first trigger) and the trigger form.
 */
export function TriggerFields({
  form,
  types,
  checklists,
}: {
  form: UseFormReturn<TriggerFormValues>
  types: AssetTypeOption[]
  checklists: Checklist[]
}) {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = form
  const [typeId, rows] = useWatch({ control, name: ['assetTypeId', 'rows'] })
  // The type waiting for a yes, because the rows of the other type would go.
  const [nextType, setNextType] = useState<string | null>(null)
  const changeType = (id: string) => {
    setValue('assetTypeId', id, { shouldValidate: true })
    setValue('rows', [])
    setNextType(null)
  }

  return (
    <div className="flex flex-col gap-4">
      <SearchSelect
        label="Asset type *"
        placeholder="Type a type or a category…"
        value={typeId}
        error={errors.assetTypeId?.message}
        onChange={(id) => {
          if (id === typeId) return
          if (rows.length > 0) setNextType(id)
          else changeType(id)
        }}
        options={types.map((t) => ({
          value: String(t.id),
          label: `${t.categoryName} · ${t.name}`,
        }))}
      />
      <ConfirmDialog
        open={nextType !== null}
        onClose={() => setNextType(null)}
        title="Change asset type"
        description={`A trigger maintains one asset type: ${rows.length === 1 ? 'the asset row is' : `the ${rows.length} asset rows are`} removed.`}
        confirmLabel="Change type"
        onConfirm={() => nextType !== null && changeType(nextType)}
      />
      <div className="grid gap-4 sm:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)]">
        <Select
          label="Checklist *"
          placeholder="Choose…"
          error={errors.checklistId?.message}
          {...register('checklistId')}
        >
          {checklists.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name} ({c.tasks.length} items)
            </option>
          ))}
        </Select>
        <Select label="Urgency" {...register('priority')}>
          {URGENCIES.map((u) => (
            <option key={u} value={u}>
              {URGENCY_LABELS[u]}
            </option>
          ))}
        </Select>
        <TextField
          label="Hours per asset"
          type="number"
          step="0.25"
          min="0.25"
          inputMode="decimal"
          error={errors.estimatedHours?.message}
          {...register('estimatedHours')}
        />
      </div>
      <div className="grid gap-4 sm:grid-cols-3">
        <TextField
          label="Every *"
          type="number"
          min="1"
          max="365"
          inputMode="numeric"
          error={errors.frequency?.message}
          {...register('frequency')}
        />
        <Select label="Unit" {...register('frequencyType')}>
          {FREQUENCY_UNITS.map((u) => (
            <option key={u} value={u}>
              {FREQUENCY_LABELS[u]}
            </option>
          ))}
        </Select>
        <TextField
          label="Make it ahead (days)"
          type="number"
          min="0"
          max="30"
          inputMode="numeric"
          error={errors.leadDays?.message}
          {...register('leadDays')}
        />
      </div>
    </div>
  )
}

// ---------------------------------------------------------------------------------------------------------------------
// Asset rows
// ---------------------------------------------------------------------------------------------------------------------

const today = () => new Date().toLocaleDateString('en-CA') // yyyy-MM-dd, local day

/** A new row starts on the plan's start, or today when the plan already started (no start in the past). */
function defaultStart(planStart: string) {
  const now = today()
  return planStart && planStart > now ? planStart : now
}

/**
 * The asset rows of a trigger, in their own full-width section (a table needs the width, like UpKeep). Wide enough:
 * one table row each; narrow: each row stacks its fields with their labels.
 */
export function TriggerAssetRows({
  form,
  technicians,
  assets,
  takenAssetIds = [],
  buildingId,
  planStart,
  planEnd,
}: RowsProps) {
  const { control } = form
  const { fields, append, remove } = useFieldArray({ control, name: 'rows' })
  const rows = useWatch({ control, name: 'rows' }) ?? []
  const [bulk, setBulk] = useState(false)
  const typeId = useWatch({ control, name: 'assetTypeId' })
  const options = assets.data ?? []
  // One building per plan: the plan's, else the building of the first asset chosen here.
  const picked = rows.map((r) => r.assetId).filter((id) => id !== '')
  const building =
    buildingId ?? options.find((a) => picked.includes(String(a.id)))?.location.buildingId
  const usable = options.filter(
    (a) =>
      !takenAssetIds.includes(a.id) &&
      (building === undefined || a.location.buildingId === building),
  )
  const errors = form.formState.errors.rows
  const add = (patch: Partial<AssetRowValues> = {}) =>
    append(newRow(defaultStart(planStart), planEnd, patch), { shouldFocus: false })

  return (
    <div className="@container flex flex-col gap-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span className="text-muted text-xs tabular-nums">
          {fields.length} {fields.length === 1 ? 'asset' : 'assets'}
        </span>
        <div className="flex gap-2">
          <Button onClick={() => add()} disabled={options.length === 0}>
            <Icon name="plus" className="size-4" />
            Add row
          </Button>
          <Button onClick={() => setBulk(true)} disabled={options.length === 0}>
            <Icon name="checklist" className="size-4" />
            Bulk select assets
          </Button>
        </div>
      </div>

      {typeId === '' ? (
        <p className="border-border rounded-control text-muted border border-dashed px-4 py-6 text-center text-sm">
          Choose the asset type first.
        </p>
      ) : assets.isPending ? (
        <LoadingBlock rows={3} />
      ) : assets.error ? (
        <ErrorBlock
          what="the assets"
          message={assets.error.message}
          onRetry={() => void assets.refetch()}
        />
      ) : fields.length === 0 ? (
        <p className="border-border rounded-control text-muted border border-dashed px-4 py-6 text-center text-sm">
          {options.length === 0
            ? 'No asset of this type in your buildings.'
            : 'No asset yet. Add a row, or pick several with Bulk select.'}
        </p>
      ) : (
        <div className="border-border rounded-control overflow-hidden border">
          {/* Column titles on wide screens; each row shows its own labels on small ones. */}
          <div className="text-muted bg-raised hidden grid-cols-[2rem_minmax(0,1.1fr)_minmax(0,1.4fr)_9.5rem_9.5rem_minmax(0,1.2fr)_2.5rem] gap-2 px-2 py-2 text-xs @3xl:grid">
            <span className="text-right">#</span>
            <span>location</span>
            <span>asset</span>
            <span>start date</span>
            <span>end date</span>
            <span>technician</span>
            <span />
          </div>
          <ol className="divide-rule divide-y">
            {fields.map((field, i) => (
              <AssetRow
                key={field.id}
                index={i}
                form={form}
                row={rows[i] ?? newRow('', '')}
                rows={rows}
                usable={usable}
                technicians={technicians}
                errors={errors?.[i]}
                onRemove={() => remove(i)}
              />
            ))}
          </ol>
        </div>
      )}
      {(errors?.message || errors?.root?.message) && (
        <p className="text-negative text-xs">{errors?.message ?? errors?.root?.message}</p>
      )}

      <BulkSelectDialog
        open={bulk}
        onClose={() => setBulk(false)}
        usable={usable}
        already={picked}
        onAdd={(chosen) => {
          chosen.forEach((a) => add({ location: locationKey(a), assetId: String(a.id) }))
          setBulk(false)
        }}
      />
    </div>
  )
}

type RowErrors = NonNullable<
  UseFormReturn<TriggerFormValues>['formState']['errors']['rows']
>[number]

function AssetRow({
  index: i,
  form,
  row,
  rows,
  usable,
  technicians,
  errors,
  onRemove,
}: {
  index: number
  form: UseFormReturn<TriggerFormValues>
  row: AssetRowValues
  rows: AssetRowValues[]
  usable: AssetOption[]
  technicians: TechnicianOption[]
  errors: RowErrors | undefined
  onRemove: () => void
}) {
  const { register, setValue } = form
  // Locations: every room that still has an asset free for this row, grouped by building.
  const takenElsewhere = rows.filter((_, j) => j !== i).map((r) => r.assetId)
  const free = usable.filter((a) => !takenElsewhere.includes(String(a.id)))
  const locations = new Map<string, AssetOption>()
  for (const a of free) if (!locations.has(locationKey(a))) locations.set(locationKey(a), a)
  const inLocation = row.location ? free.filter((a) => locationKey(a) === row.location) : free
  const complete = rowComplete(row)
  const label = 'text-muted mb-1 block text-xs @3xl:sr-only'
  const field = (error?: string) => controlClass(error) + ' h-9'

  return (
    <li className="grid grid-cols-1 gap-2 px-2 py-2 @3xl:grid-cols-[2rem_minmax(0,1.1fr)_minmax(0,1.4fr)_9.5rem_9.5rem_minmax(0,1.2fr)_2.5rem] @3xl:items-start">
      <span className="text-muted pt-2 text-right text-xs tabular-nums @max-3xl:hidden">
        {i + 1}
      </span>
      <label className="min-w-0">
        <span className={label}>Location</span>
        <select
          aria-label={`Location of row ${i + 1}`}
          className={field(errors?.location?.message)}
          {...register(`rows.${i}.location`, {
            // A new location keeps the asset only when it is in that room.
            onChange: (e: React.ChangeEvent<HTMLSelectElement>) => {
              const asset = usable.find((a) => String(a.id) === row.assetId)
              if (!asset || locationKey(asset) !== e.target.value) setValue(`rows.${i}.assetId`, '')
            },
          })}
        >
          <option value="">Choose…</option>
          {groupByBuilding([...locations.values()]).map(([building, list]) => (
            <optgroup key={building} label={building}>
              {list.map((a) => (
                <option key={locationKey(a)} value={locationKey(a)}>
                  {a.location.floorName} · {a.location.roomName}
                </option>
              ))}
            </optgroup>
          ))}
        </select>
        <RowError message={errors?.location?.message} />
      </label>
      <label className="min-w-0">
        <span className={label}>Asset</span>
        <select
          aria-label={`Asset of row ${i + 1}`}
          className={field(errors?.assetId?.message)}
          {...register(`rows.${i}.assetId`, {
            // Choosing the asset first fills its location.
            onChange: (e: React.ChangeEvent<HTMLSelectElement>) => {
              const asset = usable.find((a) => String(a.id) === e.target.value)
              if (asset)
                setValue(`rows.${i}.location`, locationKey(asset), {
                  shouldValidate: !!errors?.location,
                })
            },
          })}
        >
          <option value="">Choose…</option>
          {inLocation.map((a) => (
            <option key={a.id} value={a.id}>
              {a.name}
              {row.location ? '' : ` — ${a.location.floorName}, ${a.location.roomName}`}
            </option>
          ))}
        </select>
        <RowError message={errors?.assetId?.message} />
      </label>
      <label className="min-w-0">
        <span className={label}>Start date</span>
        <input
          type="date"
          aria-label={`Start date of row ${i + 1}`}
          className={field(errors?.startDate?.message)}
          {...register(`rows.${i}.startDate`)}
        />
        <RowError message={errors?.startDate?.message} />
      </label>
      <label className="min-w-0">
        <span className={label}>End date</span>
        <input
          type="date"
          aria-label={`End date of row ${i + 1}`}
          className={field(errors?.endDate?.message)}
          {...register(`rows.${i}.endDate`)}
        />
        <RowError message={errors?.endDate?.message} />
      </label>
      <label className="min-w-0">
        <span className={label}>Technician</span>
        {/* Leader 01/12: only a complete row (location, asset, start, end) opens the technician. */}
        <select
          aria-label={`Technician of row ${i + 1}`}
          disabled={!complete}
          title={complete ? undefined : 'Fill the location, asset and both dates first'}
          className={field()}
          {...register(`rows.${i}.technicianId`)}
        >
          <option value="">{complete ? 'I assign each time' : 'Fill the row first'}</option>
          {technicians.map((t) => (
            <option key={t.id} value={t.id}>
              {t.fullName} ({t.openCases} open)
            </option>
          ))}
        </select>
      </label>
      <div className="flex justify-end @3xl:pt-0.5">
        <Button variant="ghost" aria-label={`Remove row ${i + 1}`} onClick={onRemove}>
          <Icon name="close" className="size-4" />
          <span className="@3xl:sr-only">Remove</span>
        </Button>
      </div>
    </li>
  )
}

function RowError({ message }: { message?: string }) {
  return message ? <span className="text-negative mt-1 block text-xs">{message}</span> : null
}

/** UpKeep's "Bulk select assets": tick several assets, each becomes a row with the plan's dates. */
function BulkSelectDialog({
  open,
  onClose,
  usable,
  already,
  onAdd,
}: {
  open: boolean
  onClose: () => void
  usable: AssetOption[]
  already: string[]
  onAdd: (chosen: AssetOption[]) => void
}) {
  const [search, setSearch] = useState('')
  const [chosen, setChosen] = useState<number[]>([])
  const words = search.trim().toLowerCase()
  const shown = usable.filter(
    (a) =>
      !already.includes(String(a.id)) &&
      (!words ||
        `${a.name} ${a.location.floorName} ${a.location.roomName}`.toLowerCase().includes(words)),
  )
  // One building per plan: once one asset is ticked, only its building stays open.
  const building = usable.find((a) => chosen.includes(a.id))?.location.buildingId
  const close = () => {
    setChosen([])
    setSearch('')
    onClose()
  }

  return (
    <Dialog
      open={open}
      onClose={close}
      wide
      title="Bulk select assets"
      description="Each asset you tick becomes a row with the plan's dates. Change a row's dates or technician afterwards."
    >
      <SearchInput
        label="Search assets"
        placeholder="Name, floor or room"
        value={search}
        onChange={(e) => setSearch(e.target.value)}
      />
      {shown.length === 0 ? (
        <p className="text-muted mt-3 text-sm">
          {words ? `No asset matches “${search}”.` : 'Every asset is already in a row.'}
        </p>
      ) : (
        <div className="mt-3 flex max-h-96 flex-col gap-3 overflow-y-auto overscroll-contain">
          {groupByBuilding(shown).map(([name, list]) => {
            const other = building !== undefined && list[0]?.location.buildingId !== building
            return (
              <fieldset key={name} disabled={other} className="flex min-w-0 flex-col">
                <legend className="text-muted mb-1 text-xs">
                  {name}
                  {other && ' · one building per plan'}
                </legend>
                <ul className="border-border rounded-control divide-rule divide-y border">
                  {list.map((a) => (
                    <li key={a.id}>
                      <label className="hover:bg-raised flex items-center gap-3 px-3 py-2 text-sm has-disabled:opacity-50">
                        <input
                          type="checkbox"
                          className="accent-primary size-4 flex-none"
                          checked={chosen.includes(a.id)}
                          onChange={(e) =>
                            setChosen((c) =>
                              e.target.checked ? [...c, a.id] : c.filter((id) => id !== a.id),
                            )
                          }
                        />
                        <span className="min-w-0 flex-1 truncate">{a.name}</span>
                        <span className="text-muted flex-none text-xs">
                          {a.location.floorName}, {a.location.roomName}
                        </span>
                      </label>
                    </li>
                  ))}
                </ul>
              </fieldset>
            )
          })}
        </div>
      )}
      <DialogActions>
        <Button variant="ghost" onClick={close}>
          Back
        </Button>
        <Button
          variant="primary"
          disabled={chosen.length === 0}
          onClick={() => {
            onAdd(usable.filter((a) => chosen.includes(a.id)))
            setChosen([])
            setSearch('')
          }}
        >
          Add {chosen.length || ''} {chosen.length === 1 ? 'asset' : 'assets'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}

function groupByBuilding(assets: AssetOption[]): [string, AssetOption[]][] {
  const groups = new Map<string, AssetOption[]>()
  for (const a of assets) {
    const key = a.location.buildingName
    groups.set(key, [...(groups.get(key) ?? []), a])
  }
  return [...groups.entries()]
}
