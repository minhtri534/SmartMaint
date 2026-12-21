import { zodResolver } from '@hookform/resolvers/zod'
import { useState, type ReactNode } from 'react'
import { useForm, type FieldValues, type Resolver } from 'react-hook-form'
import { useSearchParams } from 'react-router'
import { TreePill } from '@/features/facilities'
import {
  Alert,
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
  PageHeader,
  SearchInput,
  Select,
  SortHeader,
  sortRows,
  Tabs,
  TextField,
  useTableSort,
} from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { useCatalogArchive, useCatalogDelete, useCatalogList, useCatalogSave } from '../hooks'
import {
  assetCategorySchema,
  assetTypeSchema,
  caseCategorySchema,
  manufacturerSchema,
  specialtySchema,
  type AssetCategoryValues,
  type AssetTypeValues,
  type CaseCategoryValues,
  type ManufacturerValues,
  type SpecialtyValues,
} from '../schemas'
import type {
  AssetCategory,
  AssetType,
  CaseCategory,
  CatalogList,
  Manufacturer,
  Specialty,
} from '../types'

const TABS = [
  { value: 'case-categories', label: 'Fault categories' },
  { value: 'asset-categories', label: 'Asset categories' },
  { value: 'asset-types', label: 'Asset types' },
  { value: 'manufacturers', label: 'Manufacturers' },
  { value: 'specialties', label: 'Specialties' },
] as const satisfies readonly { value: CatalogList; label: string }[]

/**
 * ADM-06 Maintenance categories (Administrator): the lists every other screen chooses from, shared by every building
 * (A03). An item still in use cannot be deleted. A fault category in use and any specialty can be archived instead:
 * it leaves the pick lists and stays on the records that have it.
 */
export function CatalogPage() {
  const [params, setParams] = useSearchParams()
  const tab = TABS.find((t) => t.value === params.get('list'))?.value ?? 'case-categories'

  return (
    <div className="flex flex-col gap-5">
      <PageHeader title="Catalog" />
      <Tabs items={TABS} value={tab} onChange={(v) => setParams({ list: v }, { replace: true })} />
      {tab === 'case-categories' && (
        <ListSection<CaseCategory>
          list={tab}
          noun="fault category"
          countLabel="Cases"
          countIcon="requests"
          archive="when-used"
          nameOf={(c) => c.name}
          columns={['Fault category', 'Asset type']}
          cells={(c) => [
            <span key="name" className="font-medium">
              {c.name}
            </span>,
            c.assetTypeName ?? (
              <span key="all" className="text-muted">
                All
              </span>
            ),
          ]}
          form={(item, done) => <CaseCategoryForm item={item} onDone={done} />}
        />
      )}
      {tab === 'asset-categories' && (
        <ListSection<AssetCategory>
          list={tab}
          noun="asset category"
          countLabel="Assets"
          countIcon="box"
          countOf={(c) => c.assetCount}
          nameOf={(c) => c.categoryName}
          columns={['Category', 'Code']}
          cells={(c) => [
            c.categoryName,
            <span key="code" className="font-mono text-xs">
              {c.code}
            </span>,
          ]}
          form={(item, done) => <AssetCategoryForm item={item} onDone={done} />}
        />
      )}
      {tab === 'asset-types' && (
        <ListSection<AssetType>
          list={tab}
          noun="asset type"
          countLabel="Assets"
          countIcon="box"
          countOf={(t) => t.assetCount}
          nameOf={(t) => t.name}
          columns={['Type', 'Code']}
          cells={(t) => [
            <span key="name" className="flex items-center gap-2">
              <span className="min-w-0">
                <span className="block font-medium">{t.name}</span>
                <span className="text-muted block text-[13px]">{t.categoryName}</span>
              </span>
              {t.tracking === 'bulk' && (
                <TreePill icon="layers" value="Lot" label="Counted as lots" />
              )}
            </span>,
            <span key="code" className="font-mono text-xs">
              {t.code}
            </span>,
          ]}
          form={(item, done) => <AssetTypeForm item={item} onDone={done} />}
        />
      )}
      {tab === 'manufacturers' && (
        <ListSection<Manufacturer>
          list={tab}
          noun="manufacturer"
          countLabel="Assets"
          countIcon="box"
          nameOf={(m) => m.name}
          columns={['Manufacturer', 'Contact']}
          cells={(m) => [m.name, [m.phoneNumber, m.email].filter(Boolean).join(' · ') || '—']}
          form={(item, done) => <ManufacturerForm item={item} onDone={done} />}
        />
      )}
      {tab === 'specialties' && (
        <ListSection<Specialty>
          list={tab}
          noun="specialty"
          countLabel="Technicians"
          countIcon="wrench"
          archive="always"
          nameOf={(x) => x.name}
          columns={['Specialty']}
          cells={(s) => [s.name]}
          form={(item, done) => <SpecialtyForm item={item} onDone={done} />}
        />
      )}
    </div>
  )
}

// ----- one list: table + add / edit dialog + delete -------------------------------------------------------------

function ListSection<T extends { id: number; usedBy: number; archivedAt?: string | null }>({
  list,
  noun,
  countLabel,
  countIcon,
  countOf = (item) => item.usedBy,
  archive,
  nameOf,
  columns,
  cells,
  form,
}: {
  list: CatalogList
  noun: string
  /** What the number column counts, one word, and its icon. */
  countLabel: string
  countIcon: IconName
  countOf?: (item: T) => number
  /** Which rows offer Archive; left out = the list cannot be archived. */
  archive?: 'when-used' | 'always'
  /** What the search looks in and the first column sorts by. */
  nameOf: (item: T) => string
  columns: string[]
  cells: (item: T) => ReactNode[]
  form: (item: T | null, done: () => void) => ReactNode
}) {
  const items = useCatalogList<T>(list)
  const remove = useCatalogDelete(list)
  const setArchived = useCatalogArchive(list)
  const [editing, setEditing] = useState<{ item: T | null } | null>(null)
  const [deleting, setDeleting] = useState<T | null>(null)
  const [archiving, setArchiving] = useState<T | null>(null)
  const [search, setSearch] = useState('')
  const { sort, toggle } = useTableSort<'name' | 'count'>()

  if (items.isPending) return <LoadingBlock rows={6} />
  if (items.error)
    return (
      <ErrorBlock
        what={`the ${noun}s`}
        message={items.error.message}
        onRetry={() => void items.refetch()}
      />
    )

  const words = search.trim().toLowerCase()
  const rows = sortRows(
    items.data.filter((item) => !words || nameOf(item).toLowerCase().includes(words)),
    sort,
    { name: nameOf, count: countOf },
  )

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <SearchInput
          label={`Search ${noun}`}
          placeholder="Search"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <Button
          variant="primary"
          aria-label={`New ${noun}`}
          onClick={() => setEditing({ item: null })}
        >
          <Icon name="plus" /> New
        </Button>
      </div>
      {items.data.length === 0 ? (
        <EmptyBlock>{`No ${noun} yet.`}</EmptyBlock>
      ) : rows.length === 0 ? (
        <EmptyBlock>{`No match for “${search}”.`}</EmptyBlock>
      ) : (
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-border text-muted border-b text-xs">
              {columns.map((c, i) =>
                i === 0 ? (
                  <SortHeader key={c} sortKey="name" sort={sort} onSort={toggle}>
                    {c}
                  </SortHeader>
                ) : (
                  <th key={c} className="h-9 pr-4 font-normal">
                    {c}
                  </th>
                ),
              )}
              <SortHeader sortKey="count" sort={sort} onSort={toggle} align="right">
                {countLabel}
              </SortHeader>
              <th className="h-9" />
            </tr>
          </thead>
          <tbody>
            {rows.map((item) => (
              <tr
                key={item.id}
                className={cn(
                  'border-rule border-b align-top last:border-0',
                  item.archivedAt && 'text-muted',
                )}
              >
                {cells(item).map((cell, i) => (
                  <td key={i} className="py-3 pr-4">
                    {cell}
                    {i === 0 && item.archivedAt && (
                      <span className="ml-2 inline-block align-middle">
                        <Badge>Archived</Badge>
                      </span>
                    )}
                  </td>
                ))}
                <td className="py-3 pr-4 text-right">
                  <span className="inline-flex">
                    <TreePill icon={countIcon} value={countOf(item)} label={countLabel} />
                  </span>
                </td>
                {/* Delete and Archive sit before Edit, so every Edit lands on the same right edge. */}
                <td className="py-1.5 text-right whitespace-nowrap">
                  {item.usedBy === 0 && (
                    <RowAction
                      icon="close"
                      danger
                      label={`Delete ${nameOf(item)}`}
                      onClick={() => (remove.reset(), setDeleting(item))}
                    />
                  )}
                  {item.archivedAt ? (
                    <RowAction
                      icon="back"
                      label={`Restore ${nameOf(item)}`}
                      loading={setArchived.isPending && setArchived.variables?.id === item.id}
                      onClick={() => setArchived.mutate({ id: item.id, archived: false })}
                    />
                  ) : (
                    <>
                      {(archive === 'always' || (archive === 'when-used' && item.usedBy > 0)) && (
                        <RowAction
                          icon="box"
                          label={`Archive ${nameOf(item)}`}
                          onClick={() => (setArchived.reset(), setArchiving(item))}
                        />
                      )}
                      <RowAction
                        icon="compose"
                        label={`Edit ${nameOf(item)}`}
                        onClick={() => setEditing({ item })}
                      />
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}

      {editing && (
        <Dialog
          open
          onClose={() => setEditing(null)}
          title={`${editing.item ? 'Edit' : 'New'} ${noun}`}
        >
          {form(editing.item, () => setEditing(null))}
        </Dialog>
      )}
      {deleting && (
        <ConfirmDialog
          open
          onClose={() => setDeleting(null)}
          title={`Delete ${noun}`}
          description="Nothing uses it."
          confirmLabel="Delete"
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          loading={remove.isPending}
          error={remove.error?.message}
        />
      )}
      {archiving && (
        <ConfirmDialog
          open
          onClose={() => setArchiving(null)}
          title={`Archive ${noun}`}
          description="Hidden from pick lists; old records keep it. You can restore it."
          confirmLabel="Archive"
          onConfirm={() =>
            setArchived.mutate(
              { id: archiving.id, archived: true },
              { onSuccess: () => setArchiving(null) },
            )
          }
          loading={setArchived.isPending}
          error={setArchived.error?.message}
        />
      )}
    </>
  )
}

/** The shared shape of the five small forms: RHF + zod, save, Back / Save buttons. */
function useCatalogForm<V extends FieldValues>(
  list: CatalogList,
  resolver: Resolver<V>,
  defaults: V,
) {
  const save = useCatalogSave(list)
  const form = useForm<V>({ resolver, defaultValues: defaults as never })
  return { save, form }
}

function FormShell({
  onSubmit,
  error,
  saving,
  onDone,
  children,
}: {
  onSubmit: () => void
  error?: string
  saving: boolean
  onDone: () => void
  children: ReactNode
}) {
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        onSubmit()
      }}
      noValidate
      className="flex flex-col gap-4"
    >
      {children}
      {error && <Alert>{error}</Alert>}
      <DialogActions>
        <Button variant="ghost" onClick={onDone}>
          Back
        </Button>
        <Button type="submit" variant="primary" loading={saving}>
          Save
        </Button>
      </DialogActions>
    </form>
  )
}

/** The asset type select keeps its saved value only if its options exist when the form mounts: load them first. */
function CaseCategoryForm({ item, onDone }: { item: CaseCategory | null; onDone: () => void }) {
  const types = useCatalogList<AssetType>('asset-types')
  if (types.error) return <Alert>{types.error.message}</Alert>
  if (!types.data) return <LoadingBlock rows={3} />
  return <CaseCategoryFields item={item} types={types.data} onDone={onDone} />
}

function CaseCategoryFields({
  item,
  types,
  onDone,
}: {
  item: CaseCategory | null
  types: AssetType[]
  onDone: () => void
}) {
  const { save, form } = useCatalogForm<CaseCategoryValues>(
    'case-categories',
    zodResolver(caseCategorySchema),
    {
      name: item?.name ?? '',
      description: item?.description ?? '',
      assetTypeId: item?.assetTypeId ? String(item.assetTypeId) : '',
    },
  )
  const { register, handleSubmit, formState } = form
  const e = formState.errors
  return (
    <FormShell
      onSubmit={handleSubmit((v) =>
        save.mutate(
          {
            id: item?.id ?? null,
            body: {
              name: v.name,
              description: v.description || null,
              assetTypeId: v.assetTypeId ? Number(v.assetTypeId) : null,
            },
          },
          { onSuccess: onDone },
        ),
      )}
      error={save.error?.message}
      saving={save.isPending}
      onDone={onDone}
    >
      <TextField
        label="Name"
        hint="e.g. Not cooling"
        error={e.name?.message}
        {...register('name')}
      />
      <Select label="Asset type" {...register('assetTypeId')}>
        <option value="">All</option>
        {types.map((t) => (
          <option key={t.id} value={t.id}>
            {t.name}
          </option>
        ))}
      </Select>
      <TextField
        label="Description"
        hint="Optional"
        error={e.description?.message}
        {...register('description')}
      />
    </FormShell>
  )
}

function AssetCategoryForm({ item, onDone }: { item: AssetCategory | null; onDone: () => void }) {
  const { save, form } = useCatalogForm<AssetCategoryValues>(
    'asset-categories',
    zodResolver(assetCategorySchema),
    {
      code: item?.code ?? '',
      categoryName: item?.categoryName ?? '',
      description: item?.description ?? '',
    },
  )
  const { register, handleSubmit, formState } = form
  return (
    <FormShell
      onSubmit={handleSubmit((v) =>
        save.mutate(
          { id: item?.id ?? null, body: { ...v, description: v.description || null } },
          { onSuccess: onDone },
        ),
      )}
      error={save.error?.message}
      saving={save.isPending}
      onDone={onDone}
    >
      <TextField
        label="Code"
        hint="e.g. HVAC"
        error={formState.errors.code?.message}
        {...register('code')}
      />
      <TextField
        label="Name"
        error={formState.errors.categoryName?.message}
        {...register('categoryName')}
      />
      <TextField label="Description" hint="Optional" {...register('description')} />
    </FormShell>
  )
}

/** The category select keeps its saved value only if its options exist when the form mounts: load them first. */
function AssetTypeForm({ item, onDone }: { item: AssetType | null; onDone: () => void }) {
  const categories = useCatalogList<AssetCategory>('asset-categories')
  if (categories.error) return <Alert>{categories.error.message}</Alert>
  if (!categories.data) return <LoadingBlock rows={4} />
  return <AssetTypeFields item={item} categories={categories.data} onDone={onDone} />
}

function AssetTypeFields({
  item,
  categories,
  onDone,
}: {
  item: AssetType | null
  categories: AssetCategory[]
  onDone: () => void
}) {
  const { save, form } = useCatalogForm<AssetTypeValues>(
    'asset-types',
    zodResolver(assetTypeSchema),
    {
      categoryId: item ? String(item.categoryId) : '',
      code: item?.code ?? '',
      name: item?.name ?? '',
      description: item?.description ?? '',
      tracking: item?.tracking ?? 'item',
    },
  )
  const { register, handleSubmit, formState } = form
  return (
    <FormShell
      onSubmit={handleSubmit((v) =>
        save.mutate(
          {
            id: item?.id ?? null,
            body: {
              ...v,
              categoryId: Number(v.categoryId),
              description: v.description || null,
            },
          },
          { onSuccess: onDone },
        ),
      )}
      error={save.error?.message}
      saving={save.isPending}
      onDone={onDone}
    >
      <Select
        label="Category"
        placeholder="Choose a category"
        error={formState.errors.categoryId?.message}
        {...register('categoryId')}
      >
        {categories.map((c) => (
          <option key={c.id} value={c.id}>
            {c.categoryName}
          </option>
        ))}
      </Select>
      <TextField
        label="Code"
        hint="e.g. AC-SPLIT"
        error={formState.errors.code?.message}
        {...register('code')}
      />
      <TextField label="Name" error={formState.errors.name?.message} {...register('name')} />
      <TextField label="Description" hint="Optional" {...register('description')} />
      <Select label="Counted as" {...register('tracking')}>
        <option value="item">Single items (own QR)</option>
        <option value="bulk">Lots (lights, sockets…)</option>
      </Select>
    </FormShell>
  )
}

function ManufacturerForm({ item, onDone }: { item: Manufacturer | null; onDone: () => void }) {
  const { save, form } = useCatalogForm<ManufacturerValues>(
    'manufacturers',
    zodResolver(manufacturerSchema),
    {
      name: item?.name ?? '',
      phoneNumber: item?.phoneNumber ?? '',
      email: item?.email ?? '',
    },
  )
  const { register, handleSubmit, formState } = form
  return (
    <FormShell
      onSubmit={handleSubmit((v) =>
        save.mutate(
          {
            id: item?.id ?? null,
            body: { name: v.name, phoneNumber: v.phoneNumber || null, email: v.email || null },
          },
          { onSuccess: onDone },
        ),
      )}
      error={save.error?.message}
      saving={save.isPending}
      onDone={onDone}
    >
      <TextField label="Name" error={formState.errors.name?.message} {...register('name')} />
      <TextField
        label="Phone"
        hint="Optional"
        error={formState.errors.phoneNumber?.message}
        {...register('phoneNumber')}
      />
      <TextField
        label="E-mail"
        hint="Optional"
        error={formState.errors.email?.message}
        {...register('email')}
      />
    </FormShell>
  )
}

function SpecialtyForm({ item, onDone }: { item: Specialty | null; onDone: () => void }) {
  const { save, form } = useCatalogForm<SpecialtyValues>(
    'specialties',
    zodResolver(specialtySchema),
    {
      name: item?.name ?? '',
    },
  )
  const { register, handleSubmit, formState } = form
  return (
    <FormShell
      onSubmit={handleSubmit((v) =>
        save.mutate({ id: item?.id ?? null, body: v }, { onSuccess: onDone }),
      )}
      error={save.error?.message}
      saving={save.isPending}
      onDone={onDone}
    >
      <TextField
        label="Name"
        hint="e.g. Elevator"
        error={formState.errors.name?.message}
        {...register('name')}
      />
    </FormShell>
  )
}

/** An icon button at the end of a row (council 21/12): the words are in its label and tooltip. */
function RowAction({
  icon,
  label,
  onClick,
  danger,
  loading,
}: {
  icon: IconName
  label: string
  onClick: () => void
  danger?: boolean
  loading?: boolean
}) {
  return (
    <Button
      variant="ghost"
      aria-label={label}
      title={label}
      loading={loading}
      onClick={onClick}
      className={cn('text-muted! w-8 px-0', danger ? 'hover:text-negative!' : 'hover:text-ink!')}
    >
      {!loading && <Icon name={icon} />}
    </Button>
  )
}
