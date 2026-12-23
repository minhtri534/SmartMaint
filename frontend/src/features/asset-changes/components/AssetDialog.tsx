import { useState } from 'react'
import { PhotoPicker } from '@/features/cases/components/PhotoPicker'
import { dayKey } from '@/features/schedule/week'
import { Button, Dialog, DialogActions, Icon, SearchSelect, Select, TextField } from '@/shared/ui'
import type { Line } from '../tree'
import type { AssetSpec, AssetTypeOption, ManufacturerOption } from '../types'

/** Mirrors backend AssetRules (council 21/12). */
const MAX_QUANTITY = 100_000
const MAX_SPECS = 20
/** The local date (Vietnam), not the UTC one: before 07:00 toISOString() would still give yesterday. */
const today = () => dayKey(new Date())

/** "" stays empty, anything else must be a whole number. */
const whole = (s: string) => (s.trim() === '' ? null : /^\d+$/.test(s.trim()) ? Number(s) : NaN)

/**
 * A new asset or the edit of one on the building tree. Council 21/12: a bulk type (lights, sockets) is kept as one lot
 * with a quantity; every asset may have a serial, model, production date, install date, a photo and free specs rows.
 */
export function AssetDialog({
  title,
  line,
  photoUrl,
  types,
  makers,
  onClose,
  onSave,
  saveLabel = 'Save',
}: {
  title: string
  line: Line
  /** Shows the photo the line keeps (its stored path is in line.photo). */
  photoUrl: string | null
  types: AssetTypeOption[]
  makers: ManufacturerOption[]
  onClose: () => void
  onSave: (line: Line) => void
  /** "Save and next" while several new assets are filled in one after the other. */
  saveLabel?: string
}) {
  const [name, setName] = useState(line.name ?? '')
  const [typeId, setTypeId] = useState(line.typeId ? String(line.typeId) : '')
  const [makerId, setMakerId] = useState(line.manufacturerId ? String(line.manufacturerId) : '')
  const [warranty, setWarranty] = useState(line.warrantyEndDate ?? '')
  const [copyright, setCopyright] = useState(line.hasCopyright ?? false)
  const [quantity, setQuantity] = useState(String(line.quantity ?? 1))
  const [serial, setSerial] = useState(line.serialNumber ?? '')
  const [model, setModel] = useState(line.model ?? '')
  const [productionDate, setProductionDate] = useState(line.productionDate ?? '')
  const [installDate, setInstallDate] = useState(line.installDate ?? '')
  // A data URL is a new photo; a stored path ("assets/…") keeps the current one.
  const [photo, setPhoto] = useState(line.photo ?? null)
  const [specs, setSpecs] = useState<AssetSpec[]>(line.specs ?? [])
  const [tried, setTried] = useState(false)

  const type = types.find((t) => String(t.id) === typeId)
  const bulk = type?.tracking === 'bulk'
  const qty = whole(quantity)

  const errors = {
    name: name.trim().length < 2 || name.trim().length > 150 ? '2 to 150 characters.' : null,
    type: typeId === '' ? 'Choose the asset type.' : null,
    quantity:
      bulk && (qty === null || Number.isNaN(qty) || qty < 1 || qty > MAX_QUANTITY)
        ? `A whole number from 1 to ${MAX_QUANTITY.toLocaleString('en-US')}.`
        : null,
    serial: serial.trim().length > 100 ? 'At most 100 characters.' : null,
    model: model.trim().length > 100 ? 'At most 100 characters.' : null,
    productionDate:
      productionDate && (productionDate < '1950-01-01' || productionDate > today())
        ? 'From 01/01/1950 to today.'
        : null,
    installDate:
      installDate && (installDate < '1990-01-01' || installDate > today())
        ? 'From 01/01/1990 to today.'
        : installDate && productionDate && installDate < productionDate
          ? 'Cannot be before the production date.'
          : null,
    warranty:
      warranty && (warranty < '1990-01-01' || warranty > '2099-12-31')
        ? 'From 1990 to 2099.'
        : null,
    specs:
      specs.length > MAX_SPECS
        ? `At most ${MAX_SPECS} rows.`
        : specs.some(
              (s) =>
                (s.name.trim() || s.value.trim()) &&
                (!s.name.trim() ||
                  s.name.trim().length > 50 ||
                  !s.value.trim() ||
                  s.value.trim().length > 200),
            )
          ? 'Each row needs a name (up to 50) and a value (up to 200).'
          : null,
  }
  const show = (e: string | null) => (tried ? (e ?? undefined) : undefined)

  const setSpec = (i: number, patch: Partial<AssetSpec>) =>
    setSpecs((all) => all.map((s, j) => (j === i ? { ...s, ...patch } : s)))

  return (
    <Dialog open onClose={onClose} title={title}>
      <form
        noValidate
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault()
          setTried(true)
          if (Object.values(errors).some(Boolean)) return
          onSave({
            ...line,
            name: name.trim(),
            typeId: Number(typeId),
            manufacturerId: makerId ? Number(makerId) : null,
            warrantyEndDate: warranty || null,
            hasCopyright: copyright,
            quantity: bulk ? qty : 1,
            serialNumber: serial.trim() || null,
            model: model.trim() || null,
            productionDate: productionDate || null,
            installDate: installDate || null,
            photo,
            // A new or removed photo has no saved URL until the next save.
            photoUrl: photo === line.photo ? line.photoUrl : null,
            specs: specs
              .filter((s) => s.name.trim())
              .map((s) => ({ name: s.name.trim(), value: s.value.trim() })),
          })
        }}
      >
        <TextField
          label="Name"
          placeholder="e.g. Split AC Daikin 1.5HP (#AC-503)"
          value={name}
          error={show(errors.name)}
          onChange={(e) => setName(e.target.value)}
        />
        {/* Meeting note 01/12: with hundreds of types a dropdown is too long: type to find the type or its category. */}
        <SearchSelect
          label="Type"
          placeholder="Type a type or a category…"
          value={typeId}
          error={show(errors.type)}
          onChange={setTypeId}
          options={types.map((t) => ({
            value: String(t.id),
            label: `${t.categoryName} · ${t.name}${t.tracking === 'bulk' ? ' (lot)' : ''}`,
          }))}
        />
        {bulk && (
          <TextField
            label="Quantity"
            inputMode="numeric"
            hint="One code for the whole lot"
            value={quantity}
            error={show(errors.quantity)}
            onChange={(e) => setQuantity(e.target.value)}
          />
        )}
        <div className="grid gap-4 sm:grid-cols-2">
          <Select label="Manufacturer" value={makerId} onChange={(e) => setMakerId(e.target.value)}>
            <option value="">Unknown</option>
            {makers.map((m) => (
              <option key={m.id} value={m.id}>
                {m.name}
              </option>
            ))}
          </Select>
          <TextField
            label="Model"
            hint="Optional"
            value={model}
            error={show(errors.model)}
            onChange={(e) => setModel(e.target.value)}
          />
          <TextField
            label="Serial number"
            hint="Optional"
            value={serial}
            error={show(errors.serial)}
            onChange={(e) => setSerial(e.target.value)}
          />
          <TextField
            label="Production date"
            type="date"
            max={today()}
            hint="Optional. Only the year known? Add it to the specs."
            value={productionDate}
            error={show(errors.productionDate)}
            onChange={(e) => setProductionDate(e.target.value)}
          />
          <TextField
            label="Installed on"
            type="date"
            max={today()}
            value={installDate}
            error={show(errors.installDate)}
            onChange={(e) => setInstallDate(e.target.value)}
          />
          <TextField
            label="Warranty until"
            type="date"
            value={warranty}
            error={show(errors.warranty)}
            onChange={(e) => setWarranty(e.target.value)}
          />
        </div>
        <label className="flex items-center gap-2 text-sm">
          <input
            type="checkbox"
            className="accent-primary size-4"
            checked={copyright}
            onChange={(e) => setCopyright(e.target.checked)}
          />
          Manufacturer service only
        </label>
        <PhotoPicker
          label="Photo"
          max={1}
          hint="Optional"
          value={photo?.startsWith('data:') ? [photo] : []}
          onChange={(p) => setPhoto(p[0] ?? null)}
          saved={
            photo && !photo.startsWith('data:') && photoUrl
              ? [{ id: 0, url: photoUrl, caption: null }]
              : []
          }
          onRemoveSaved={() => setPhoto(null)}
        />
        <fieldset className="flex flex-col gap-2">
          <legend className="mb-1 text-sm font-medium">Specs</legend>
          {specs.map((s, i) => (
            <div
              key={i}
              className="grid grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)_auto] items-end gap-2"
            >
              <TextField
                label="Name"
                placeholder="Power"
                value={s.name}
                onChange={(e) => setSpec(i, { name: e.target.value })}
              />
              <TextField
                label="Value"
                placeholder="1.5 HP"
                value={s.value}
                onChange={(e) => setSpec(i, { value: e.target.value })}
              />
              <Button
                variant="ghost"
                aria-label={`Remove spec ${s.name || i + 1}`}
                onClick={() => setSpecs((all) => all.filter((_, j) => j !== i))}
              >
                <Icon name="close" />
              </Button>
            </div>
          ))}
          {tried && errors.specs && <p className="text-negative text-xs">{errors.specs}</p>}
          {specs.length < MAX_SPECS && (
            <Button
              variant="ghost"
              className="self-start"
              onClick={() => setSpecs((all) => [...all, { name: '', value: '' }])}
            >
              <Icon name="plus" /> Add spec
            </Button>
          )}
        </fieldset>
        <DialogActions>
          <Button variant="ghost" onClick={onClose}>
            Back
          </Button>
          <Button type="submit" variant="primary">
            {saveLabel}
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  )
}
