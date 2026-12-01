import { useState } from 'react'
import { useWatch, type Control, type FieldErrors, type UseFormRegister } from 'react-hook-form'
import { ErrorBlock, LoadingBlock, SearchInput, Select, TextField } from '@/shared/ui'
import type { TriggerFormValues } from '../schemas'
import {
  FREQUENCY_LABELS,
  FREQUENCY_UNITS,
  URGENCY_LABELS,
  type AssetOption,
  type Checklist,
  type TechnicianOption,
} from '../types'

const URGENCIES = ['high', 'normal', 'low'] as const

interface Props {
  register: UseFormRegister<TriggerFormValues>
  control: Control<TriggerFormValues>
  errors: FieldErrors<TriggerFormValues>
  checklists: Checklist[]
  technicians: TechnicianOption[]
  assets: { data?: AssetOption[]; isPending: boolean; error: Error | null; refetch: () => unknown }
  /** Assets already in another trigger of the plan: one asset, one trigger. */
  takenAssetIds?: number[]
  /** The plan's building, once another trigger has assets: one building per plan. */
  buildingId?: number
}

/**
 * The fields of one trigger (meeting note 01/12, decision 21): the maintenance of one kind of asset: its checklist,
 * urgency and hours, how often and from when, and its assets as a vertical list (one technician for all of them).
 * Used by the new plan form (its first trigger) and the trigger form.
 */
export function TriggerFields({
  register,
  control,
  errors,
  checklists,
  technicians,
  assets,
  takenAssetIds = [],
  buildingId,
}: Props) {
  return (
    <div className="flex flex-col gap-4">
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
      <div className="grid gap-4 sm:grid-cols-2">
        <TextField
          label="First due day *"
          type="date"
          hint="Between the plan's start and end dates."
          error={errors.startDate?.message}
          {...register('startDate')}
        />
        <Select
          label="Technician"
          hint="Empty: you assign each work order."
          {...register('technicianId')}
        >
          <option value="">I assign each time</option>
          {technicians.map((t) => (
            <option key={t.id} value={t.id}>
              {t.fullName} ({t.openCases} open)
            </option>
          ))}
        </Select>
      </div>
      <AssetList
        register={register}
        control={control}
        error={errors.assetIds?.message}
        assets={assets}
        takenAssetIds={takenAssetIds}
        buildingId={buildingId}
      />
    </div>
  )
}

/** The assets as one vertical list per building, with a search for long lists. */
function AssetList({
  register,
  control,
  error,
  assets,
  takenAssetIds,
  buildingId,
}: {
  register: UseFormRegister<TriggerFormValues>
  control: Control<TriggerFormValues>
  error: string | undefined
  assets: Props['assets']
  takenAssetIds: number[]
  buildingId: number | undefined
}) {
  const [search, setSearch] = useState('')
  const picked = useWatch({ control, name: 'assetIds' })
  const options = assets.data ?? []
  // One building per plan: the plan's, else the building of the first asset picked here.
  const building =
    buildingId ?? options.find((a) => picked.includes(String(a.id)))?.location.buildingId
  const words = search.trim().toLowerCase()
  const shown = options.filter(
    (a) =>
      !words ||
      `${a.name} ${a.location.floorName} ${a.location.roomName}`.toLowerCase().includes(words),
  )

  return (
    <div className="border-rule flex flex-col gap-3 border-t pt-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span className="text-muted text-xs">Assets * · {picked.length} chosen</span>
        <SearchInput
          label="Search assets"
          placeholder="Name, floor or room"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
      </div>
      {assets.isPending ? (
        <LoadingBlock rows={3} />
      ) : assets.error ? (
        <ErrorBlock
          what="the assets"
          message={assets.error.message}
          onRetry={() => void assets.refetch()}
        />
      ) : shown.length === 0 ? (
        <p className="text-muted text-sm">No asset matches “{search}”.</p>
      ) : (
        groupByBuilding(shown).map(([name, rows]) => {
          const other = building !== undefined && rows[0]?.location.buildingId !== building
          return (
            <fieldset key={name} disabled={other} className="flex min-w-0 flex-col">
              <legend className="text-muted mb-1 text-xs">
                {name}
                {other && ' · one building per plan'}
              </legend>
              {/* Meeting note 01/12: a vertical list, one asset per row. */}
              <ul className="border-border rounded-control divide-rule max-h-80 divide-y overflow-y-auto overscroll-contain border">
                {rows.map((a) => {
                  const taken = takenAssetIds.includes(a.id)
                  return (
                    <li key={a.id}>
                      <label className="hover:bg-raised flex items-center gap-3 px-3 py-2 text-sm has-disabled:opacity-50">
                        <input
                          type="checkbox"
                          value={a.id}
                          disabled={taken}
                          className="accent-primary size-4 flex-none"
                          {...register('assetIds')}
                        />
                        <span className="min-w-0 flex-1 truncate">{a.name}</span>
                        <span className="text-muted flex-none text-xs">
                          {a.location.floorName}, {a.location.roomName}
                          {taken && ' · in another trigger'}
                        </span>
                      </label>
                    </li>
                  )
                })}
              </ul>
            </fieldset>
          )
        })
      )}
      {error && <p className="text-negative text-xs">{error}</p>}
    </div>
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
