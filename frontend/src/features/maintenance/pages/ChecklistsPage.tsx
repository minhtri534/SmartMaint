import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useFieldArray, useForm } from 'react-hook-form'
import { useKeptState } from '@/shared/utils/trail'
import { useAuth } from '@/features/auth'
import { TreePill, TreeTile } from '@/features/facilities'
import {
  Alert,
  Button,
  ConfirmDialog,
  Dialog,
  DialogActions,
  EmptyBlock,
  ErrorBlock,
  Icon,
  LoadingBlock,
  PageHeader,
  SearchInput,
  SortHeader,
  sortRows,
  TextField,
  useTableSort,
} from '@/shared/ui'
import { errorText } from '@/lib/api-error'
import { cn } from '@/shared/utils/cn'
import { maintenanceApi } from '../api'
import { IconAction } from '../components/IconAction'
import { useChecklists, useMaintenanceMutation } from '../hooks'
import { checklistSchema, type ChecklistFormValues } from '../schemas'
import type { Checklist } from '../types'

/**
 * PM-04 Checklist templates (ERD: CaseChecklists + ChecklistTasks). A plan copies the items of its checklist onto
 * every work order it makes. Staff edit; the Manager reads. A checklist used by a plan cannot be deleted; one used by a
 * plan that runs or waits for approval cannot be edited either (the manager approved it as it is): it is copied.
 */
export function ChecklistsPage() {
  const { user } = useAuth()
  const list = useChecklists()
  const remove = useMaintenanceMutation(maintenanceApi.deleteChecklist)
  const [editing, setEditing] = useState<{ item: Checklist | null; copy?: boolean } | null>(null)
  const [deleting, setDeleting] = useState<Checklist | null>(null)
  const [openId, setOpenId] = useState<number | null>(null)
  const [search, setSearch] = useKeptState('search', '')
  const { sort, toggle } = useTableSort<'name' | 'plans'>({ key: 'name', dir: 'asc' })
  const words = search.trim().toLowerCase()
  const rows = sortRows(
    (list.data ?? []).filter(
      (c) =>
        !words ||
        c.name.toLowerCase().includes(words) ||
        c.tasks.some((t) => t.name.toLowerCase().includes(words)),
    ),
    sort,
    { name: (c) => c.name, plans: (c) => c.usedByPlans },
  )
  const canEdit = user?.role === 'staff'

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Checklists"
        actions={
          canEdit && (
            <Button variant="primary" onClick={() => setEditing({ item: null })}>
              New checklist
            </Button>
          )
        }
      />
      <SearchInput
        label="Search checklists"
        placeholder="Checklist or item"
        value={search}
        onChange={(e) => setSearch(e.target.value)}
      />
      {list.isPending ? (
        <LoadingBlock rows={5} />
      ) : list.error ? (
        <ErrorBlock
          what="the checklists"
          message={list.error.message}
          onRetry={() => void list.refetch()}
        />
      ) : list.data.length === 0 ? (
        <EmptyBlock>No checklist yet.</EmptyBlock>
      ) : rows.length === 0 ? (
        <EmptyBlock>{`No checklist matches “${search}”.`}</EmptyBlock>
      ) : (
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-border text-muted border-b text-xs">
              <SortHeader sortKey="name" sort={sort} onSort={toggle}>
                Checklist
              </SortHeader>
              <SortHeader sortKey="plans" sort={sort} onSort={toggle} align="right">
                Plans
              </SortHeader>
              {canEdit && <th className="h-9" />}
            </tr>
          </thead>
          <tbody>
            {rows.map((c) => (
              <tr key={c.id} className="border-rule border-b align-top last:border-0">
                <td className="py-2 pr-4">
                  <button
                    type="button"
                    aria-expanded={openId === c.id}
                    onClick={() => setOpenId((id) => (id === c.id ? null : c.id))}
                    className="flex min-h-12 w-full items-center gap-3 text-left"
                  >
                    <TreeTile icon="checklist" />
                    <span className="text-ink min-w-0 flex-1 truncate font-medium">{c.name}</span>
                    <TreePill icon="list" value={c.tasks.length} label="Items" />
                    <Icon
                      name="chevron"
                      className={cn(
                        'text-muted ease-snap size-4 flex-none transition-transform duration-150',
                        openId === c.id && 'rotate-90',
                      )}
                    />
                  </button>
                  {openId === c.id && (
                    <ol className="mt-1 mb-2 ml-13 flex list-decimal flex-col gap-1 pl-4 text-[13px]">
                      {c.tasks.map((t) => (
                        <li key={t.id ?? t.name}>{t.name}</li>
                      ))}
                    </ol>
                  )}
                </td>
                <td className="py-2 pr-4 text-right">
                  <span className="inline-flex min-h-12 items-center">
                    <TreePill icon="calendar" value={c.usedByPlans} label="Used by plans" />
                  </span>
                </td>
                {canEdit && (
                  <td className="py-2">
                    <span className="flex min-h-12 items-center justify-end">
                      <IconAction
                        icon={c.locked ? 'copy' : 'compose'}
                        label={
                          c.locked ? `Copy ${c.name} (a plan uses it: no edit)` : `Edit ${c.name}`
                        }
                        onClick={() => setEditing({ item: c, copy: c.locked })}
                      />
                      {c.usedByPlans === 0 && (
                        <IconAction
                          icon="close"
                          danger
                          label={`Delete ${c.name}`}
                          onClick={() => (remove.reset(), setDeleting(c))}
                        />
                      )}
                    </span>
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
      )}

      {editing && (
        <Dialog
          open
          wide
          onClose={() => setEditing(null)}
          title={
            editing.copy ? 'Copy checklist' : editing.item ? 'Edit checklist' : 'New checklist'
          }
        >
          <ChecklistForm item={editing.item} copy={editing.copy} onDone={() => setEditing(null)} />
        </Dialog>
      )}
      {deleting && (
        <ConfirmDialog
          open
          onClose={() => setDeleting(null)}
          title="Delete checklist"
          description={`${deleting.name} goes for good.`}
          confirmLabel="Delete"
          onConfirm={() =>
            remove.mutate({ id: deleting.id }, { onSuccess: () => setDeleting(null) })
          }
          loading={remove.isPending}
          error={remove.error?.message}
        />
      )}
    </div>
  )
}

function ChecklistForm({
  item,
  copy = false,
  onDone,
}: {
  item: Checklist | null
  /** Saved as a new checklist filled from the item. */
  copy?: boolean
  onDone: () => void
}) {
  const save = useMaintenanceMutation(maintenanceApi.saveChecklist)
  const {
    register,
    control,
    handleSubmit,
    formState: { errors },
  } = useForm<ChecklistFormValues>({
    resolver: zodResolver(checklistSchema),
    defaultValues: {
      name: item ? (copy ? `${item.name} (copy)`.slice(0, 120) : item.name) : '',
      description: item?.description ?? '',
      tasks: item?.tasks.map((t) => ({ name: t.name })) ?? [{ name: '' }],
    },
  })
  const tasks = useFieldArray({ control, name: 'tasks' })

  const onSubmit = handleSubmit((v) =>
    save.mutate(
      {
        id: copy ? null : (item?.id ?? null),
        name: v.name,
        description: v.description || null,
        tasks: v.tasks.map((t) => ({ name: t.name })),
      },
      { onSuccess: onDone },
    ),
  )

  return (
    <form onSubmit={onSubmit} noValidate className="flex flex-col gap-4">
      <TextField
        label="Name *"
        placeholder="e.g. Split AC monthly service"
        error={errors.name?.message}
        {...register('name')}
      />
      <TextField
        label="Description"
        error={errors.description?.message}
        {...register('description')}
      />
      <fieldset className="flex flex-col gap-2">
        <legend className="mb-1 text-sm font-medium">Items *</legend>
        {tasks.fields.map((row, i) => (
          <div key={row.id} className="flex items-start gap-2">
            <span className="text-muted mt-2.5 w-6 text-right text-sm tabular-nums">{i + 1}.</span>
            <TextField
              label={`Item ${i + 1}`}
              className="flex-1 [&_label]:sr-only"
              placeholder="e.g. Clean the filters"
              error={errors.tasks?.[i]?.name?.message}
              {...register(`tasks.${i}.name`)}
            />
            <IconAction
              icon="close"
              danger
              label={`Remove item ${i + 1}`}
              onClick={() => tasks.remove(i)}
              disabled={tasks.fields.length === 1}
            />
          </div>
        ))}
        {errors.tasks?.root?.message && (
          <p className="text-negative text-xs">{errors.tasks.root.message}</p>
        )}
        <div>
          <Button variant="secondary" onClick={() => tasks.append({ name: '' })}>
            <Icon name="plus" className="size-4" />
            Add item
          </Button>
        </div>
      </fieldset>
      {save.error && <Alert>{errorText(save.error)}</Alert>}
      <DialogActions>
        <Button variant="ghost" onClick={onDone}>
          Back
        </Button>
        <Button type="submit" variant="primary" loading={save.isPending}>
          Save
        </Button>
      </DialogActions>
    </form>
  )
}
