import { zodResolver } from '@hookform/resolvers/zod'
import { useState, type ReactNode } from 'react'
import { useFieldArray, useForm, useWatch } from 'react-hook-form'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { caseDetailPath } from '@/app/paths'
import {
  SuggestedSlots,
  TechnicianWeek,
  useSlotSuggestions,
  type PickedSlot,
} from '@/features/schedule'
import {
  Alert,
  Button,
  Card,
  CardHeader,
  ErrorBlock,
  Icon,
  LinkButton,
  LoadingBlock,
  PageHeader,
  Select,
  TextArea,
  TextField,
} from '@/shared/ui'
import type { ApiError } from '@/lib/api-error'
import { formatAssetCode } from '@/shared/utils/asset-code'
import { formatDateTime } from '@/shared/utils/format'
import { casesApi } from '../api'
import { TreePill } from '@/features/facilities/components/TreeLook'
import { IconAction, IconLine } from '../components/CaseLook'
import { ReassignDialog } from '../components/dialogs/ReassignDialog'
import { TechnicianPicker } from '../components/TechnicianPicker'
import { useCase, useCaseMutation, useFormVersion, useServiceTypes, useTechnicians } from '../hooks'
import { workOrderSchema, type WorkOrderFormValues } from '../schemas'
import {
  DONE_BY_LABELS,
  STATUS_CHANGE_LABELS,
  STATUS_LABELS,
  TASK_STATUS_LABELS,
  URGENCIES,
  URGENCY_LABELS,
  type CaseDetail,
  type ServiceType,
  type TaskLine,
  type TechnicianOption,
} from '../types'

/**
 * The staff's work order form (meeting 07/11), at /cases/:id/approve and /cases/:id/edit. It looks like the customer's
 * request form, plus the staff's fields: planned start / end and the tasks. Approve chooses the technician; Edit shows
 * who has the case with a Reassign button (meeting note 18/11), and the status change (continue / close / reopen).
 */
export function WorkOrderFormPage() {
  const id = Number(useParams().id)
  const mode = useLocation().pathname.endsWith('/approve') ? 'approve' : 'edit'
  const query = useCase(id)
  const serviceTypes = useServiceTypes()
  const technicians = useTechnicians(mode === 'approve', id)

  const above = (
    <Link to={caseDetailPath(id)} className="hover:text-ink inline-flex items-center gap-1">
      <Icon name="back" className="size-3.5" />
      {query.data?.code ?? 'Case'}
    </Link>
  )
  const title = mode === 'approve' ? 'Approve and assign' : 'Edit case'

  // Only a first load that failed: a failed refresh behind the form keeps the form and what was typed.
  const failed = [query, serviceTypes, technicians].find((q) => q.isLoadingError)
  if (failed) {
    return (
      <div className="flex flex-col gap-5">
        <PageHeader above={above} title={title} />
        <ErrorBlock
          what="the case"
          message={failed.error.message}
          onRetry={() => void failed.refetch()}
        />
      </div>
    )
  }
  if (!query.data || !serviceTypes.data || (mode === 'approve' && !technicians.data)) {
    return (
      <div className="flex flex-col gap-5">
        <PageHeader above={above} title={title} />
        <LoadingBlock rows={6} />
      </div>
    )
  }

  const c = query.data
  const allowed =
    mode === 'approve' ? c.allowedActions.includes('approve') : c.allowedActions.includes('edit')
  if (!allowed) {
    return (
      <div className="flex flex-col gap-5">
        <PageHeader above={above} title={title} />
        <Alert tone="info">
          This case can no longer be {mode === 'approve' ? 'approved' : 'edited'}.
        </Alert>
      </div>
    )
  }

  return (
    <WorkOrderForm
      mode={mode}
      caseDetail={c}
      above={above}
      serviceTypes={serviceTypes.data}
      technicians={technicians.data ?? []}
    />
  )
}

interface FormProps {
  mode: 'approve' | 'edit'
  caseDetail: CaseDetail
  above: ReactNode
  serviceTypes: ServiceType[]
  technicians: TechnicianOption[]
}

function WorkOrderForm({ mode, caseDetail: c, above, serviceTypes, technicians }: FormProps) {
  const navigate = useNavigate()
  const version = useFormVersion(c.version, [
    [c.title, c.description, c.serviceTypeId, c.urgency, c.technician?.id],
    [c.plannedStartAt, c.plannedEndAt],
    c.tasks.map((t) => [t.id, t.name, t.description]),
  ])
  const approve = useCaseMutation(casesApi.approve)
  const edit = useCaseMutation(casesApi.edit)
  const saving = approve.isPending || edit.isPending
  const error = approve.error ?? edit.error
  // The faults of this asset's type and the general ones; an archived fault stays while the case has it.
  const faults = serviceTypes.filter(
    (s) => !c.asset || s.assetTypeId === null || s.assetTypeId === c.asset.typeId,
  )
  const keepsArchived = !faults.some((s) => s.id === c.serviceTypeId)
  const finished = new Map(
    c.tasks.filter((t) => t.status !== 'pending' || t.doneBy).map((t) => [t.id, t]),
  )

  const {
    register,
    control,
    handleSubmit,
    setValue,
    setError,
    formState: { errors },
  } = useForm<WorkOrderFormValues>({
    resolver: zodResolver(workOrderSchema),
    defaultValues: {
      title: c.title,
      description: c.description,
      serviceTypeId: String(c.serviceTypeId),
      urgency: c.urgency,
      technicianId: c.technician ? String(c.technician.id) : '',
      plannedStartAt: toLocalInput(c.plannedStartAt),
      plannedEndAt: toLocalInput(c.plannedEndAt),
      tasks: c.tasks.map((t) => ({
        id: String(t.id),
        name: t.name,
        description: t.description ?? '',
      })),
      statusChange: '',
      reason: '',
    },
  })
  // keyName 'key': the rows have their own "id" (the task id).
  const tasks = useFieldArray({ control, name: 'tasks', keyName: 'key' })
  const [urgency, technicianId, statusChange, plannedStartAt, plannedEndAt] = useWatch({
    control,
    name: ['urgency', 'technicianId', 'statusChange', 'plannedStartAt', 'plannedEndAt'],
  })
  const [reassigning, setReassigning] = useState(false)
  // Done work keeps its urgency (and its deadline) unless it is reopened; the server refuses it too.
  const urgencyLocked = mode === 'edit' && c.status === 'completed' && statusChange !== 'reopen'

  // Council 21/12 (comment 7): suggested technicians and slots; a chip fills the technician and the planned window.
  const suggestions = useSlotSuggestions(mode === 'approve' ? { caseId: c.id } : null)
  // No free slot at all: leave the picker's own helpers ("Suggest with AI", "N free now") on.
  const suggestedIds = suggestions.data?.suggestions.length
    ? suggestions.data.suggestions.map((s) => s.technicianId)
    : undefined
  // No planned end: the one hour the double-booking check counts.
  const plannedStart = isoOrNull(plannedStartAt)
  const planned = plannedStart
    ? {
        start: plannedStart,
        end:
          isoOrNull(plannedEndAt) ??
          new Date(new Date(plannedStart).getTime() + 60 * 60 * 1000).toISOString(),
      }
    : null
  const weekOf =
    mode === 'approve' ? (technicianId ? Number(technicianId) : null) : (c.technician?.id ?? null)
  const picked: PickedSlot | null =
    technicianId && planned ? { technicianId: Number(technicianId), ...planned } : null
  const pick = (slot: PickedSlot) => {
    if (mode === 'approve') {
      setValue('technicianId', String(slot.technicianId), { shouldValidate: !!errors.technicianId })
    }
    setValue('plannedStartAt', toLocalInput(slot.start), {
      shouldValidate: !!errors.plannedStartAt,
    })
    setValue('plannedEndAt', toLocalInput(slot.end), { shouldValidate: !!errors.plannedEndAt })
  }

  const onSubmit = handleSubmit((v) => {
    if (mode === 'approve' && !v.technicianId) {
      setError('technicianId', { message: 'Choose a technician.' })
      return
    }
    // The expected due time is counted from the planned start until the work starts (meeting note 18/11).
    if (!c.dueAt && v.urgency !== 'emergency' && !v.plannedStartAt) {
      setError('plannedStartAt', { message: 'Choose the planned start.' })
      return
    }
    const body = {
      id: c.id,
      title: v.title,
      description: v.description,
      serviceTypeId: Number(v.serviceTypeId),
      urgency: urgencyLocked ? c.urgency : v.urgency,
      plannedStartAt: fromLocalInput(v.plannedStartAt),
      plannedEndAt: fromLocalInput(v.plannedEndAt),
      tasks: v.tasks.map((t): TaskLine => ({
        id: t.id ? Number(t.id) : null,
        name: t.name,
        description: t.description || null,
      })),
      version,
    }
    // mutateAsync, not mutate's onSuccess: the refreshed case can unmount this form before such a callback runs.
    // A failure is shown from the mutation's error below.
    if (mode === 'approve') {
      approve
        .mutateAsync({ ...body, technicianId: Number(v.technicianId) })
        .then(() => navigate(caseDetailPath(c.id), { replace: true }))
        .catch(() => undefined)
      return
    }
    edit
      .mutateAsync({
        ...body,
        statusChange: v.statusChange || null,
        reason: v.reason || null,
      })
      .then(() => navigate(caseDetailPath(c.id), { replace: true }))
      .catch((e: ApiError) => {
        // An emergency lowered before the work started needs one too; only the server knows whether it started.
        if (e.code === 'case.planned_start_required') {
          setError('plannedStartAt', { message: e.message }, { shouldFocus: true })
        }
      })
  })

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        above={above}
        title={mode === 'approve' ? 'Approve and assign' : `Edit ${c.code}`}
      />

      <form
        onSubmit={onSubmit}
        noValidate
        className="grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_340px]"
      >
        <Card padding="none" className="flex flex-col">
          <Section title="The request">
            <TextField label="Title" error={errors.title?.message} {...register('title')} />
            <TextArea
              label="Description"
              rows={4}
              error={errors.description?.message}
              {...register('description')}
            />
            <Select
              label="Fault category"
              placeholder="Choose…"
              error={errors.serviceTypeId?.message}
              {...register('serviceTypeId')}
            >
              {keepsArchived && <option value={c.serviceTypeId}>{c.serviceTypeName}</option>}
              {faults.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.name}
                </option>
              ))}
            </Select>
            <Select
              label="Urgency"
              hint={
                mode === 'approve'
                  ? `The customer chose ${URGENCY_LABELS[c.urgency]}.`
                  : urgencyLocked
                    ? 'Work done: settled.'
                    : undefined
              }
              {...register('urgency')}
            >
              {(urgencyLocked ? [c.urgency] : URGENCIES).map((u) => (
                <option key={u} value={u}>
                  {URGENCY_LABELS[u]}
                </option>
              ))}
            </Select>
            {urgency === 'emergency' && !c.isEmergencyFlow && (
              <Alert tone="info">
                Emergency: the case goes to the emergency flow with a 24/7 deadline from now.
              </Alert>
            )}
            {urgency !== 'emergency' && c.isEmergencyFlow && (
              <Alert tone="info">Not an emergency: the case goes back to the normal flow.</Alert>
            )}
            <div className="border-rule grid gap-3 border-t pt-4 text-sm sm:grid-cols-2">
              <IconLine icon="pin" label="Location">
                {c.location.roomName}
                <span className="text-muted">
                  {' '}
                  · {c.location.buildingName} · {c.location.floorName}
                </span>
              </IconLine>
              <IconLine icon="box" label="Asset">
                {c.asset ? (
                  <>
                    {c.asset.name}{' '}
                    <span className="text-muted font-mono text-xs">
                      {formatAssetCode(c.asset.id)}
                    </span>
                  </>
                ) : (
                  <span className="text-muted">Not specified</span>
                )}
              </IconLine>
            </div>
          </Section>

          <Section title="Who and when">
            {mode === 'approve' && <SuggestedSlots caseId={c.id} value={picked} onPick={pick} />}
            {mode === 'approve' ? (
              <TechnicianPicker
                technicians={technicians}
                suggestedIds={suggestedIds}
                value={technicianId}
                onChange={(id) =>
                  setValue('technicianId', id, { shouldValidate: !!errors.technicianId })
                }
                caseId={c.id}
                error={errors.technicianId?.message}
              />
            ) : (
              <div className="flex flex-wrap items-center justify-between gap-3">
                <IconLine icon="wrench" label="Technician" className="text-sm">
                  {c.technician?.fullName ?? <span className="text-muted">Not assigned</span>}
                </IconLine>
                {c.allowedActions.includes('reassign') && (
                  <Button variant="secondary" onClick={() => setReassigning(true)}>
                    {c.technician ? 'Reassign' : 'Assign a technician'}
                  </Button>
                )}
              </div>
            )}
            {weekOf !== null && (
              <TechnicianWeek caseId={c.id} technicianId={weekOf} planned={planned} onPick={pick} />
            )}
            <div className="grid gap-4 sm:grid-cols-2">
              <TextField
                label="Planned start"
                type="datetime-local"
                hint={errors.plannedStartAt ? undefined : 'Deadline counts from here.'}
                error={errors.plannedStartAt?.message}
                {...register('plannedStartAt')}
              />
              <TextField
                label="Planned end"
                type="datetime-local"
                error={errors.plannedEndAt?.message}
                hint={errors.plannedEndAt ? undefined : 'Optional.'}
                {...register('plannedEndAt')}
              />
            </div>
          </Section>

          <Section title="Tasks">
            {errors.tasks?.message && (
              <p className="text-negative text-xs">{errors.tasks.message}</p>
            )}
            <ol className="flex flex-col gap-3">
              {tasks.fields.map((row, i) => {
                const done = row.id ? finished.get(Number(row.id)) : undefined
                return (
                  <li
                    key={row.key}
                    className="border-rule grid items-start gap-2 border-b pb-3 last:border-0 sm:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_auto] sm:border-0 sm:pb-0"
                  >
                    <TextField
                      label={`Task ${i + 1}`}
                      error={errors.tasks?.[i]?.name?.message}
                      hint={
                        done
                          ? `${TASK_STATUS_LABELS[done.status]}${done.doneBy ? ` · ${DONE_BY_LABELS[done.doneBy]}` : ''}`
                          : undefined
                      }
                      {...register(`tasks.${i}.name`)}
                    />
                    <TextField
                      label="Details"
                      placeholder="Optional"
                      error={errors.tasks?.[i]?.description?.message}
                      {...register(`tasks.${i}.description`)}
                    />
                    {done ? (
                      <span className="justify-self-start sm:mt-7">
                        <TreePill icon="checkCircle" value="Done" label="Has a result" />
                      </span>
                    ) : (
                      <span className="justify-self-start sm:mt-5">
                        <IconAction
                          icon="close"
                          danger
                          label={`Remove task ${i + 1}`}
                          onClick={() => tasks.remove(i)}
                        />
                      </span>
                    )}
                  </li>
                )
              })}
            </ol>
            <div>
              <Button
                variant="ghost"
                className="-ml-3"
                onClick={() => tasks.append({ id: '', name: '', description: '' })}
              >
                <Icon name="plus" className="size-4" />
                Add a task
              </Button>
            </div>
          </Section>

          {mode === 'edit' && c.statusChanges.length > 0 && (
            <Section title="Status">
              <fieldset className="flex flex-col gap-2">
                <legend className="sr-only">Status change</legend>
                <label className="flex items-center gap-2 text-sm">
                  <input
                    type="radio"
                    value=""
                    className="accent-primary size-4"
                    {...register('statusChange')}
                  />
                  Keep it {STATUS_LABELS[c.status]}
                </label>
                {c.statusChanges.map((s) => (
                  <label key={s} className="flex items-center gap-2 text-sm">
                    <input
                      type="radio"
                      value={s}
                      className="accent-primary size-4"
                      {...register('statusChange')}
                    />
                    {STATUS_CHANGE_LABELS[s]}
                  </label>
                ))}
              </fieldset>
              {statusChange === 'reopen' && (
                <TextArea
                  label="What is not OK?"
                  rows={3}
                  placeholder="e.g. The AC cools again but still drips water."
                  error={errors.reason?.message}
                  {...register('reason')}
                />
              )}
              {statusChange === 'close' && (
                <p className="text-muted flex items-center gap-1.5 text-sm">
                  <Icon name="checklist" className="size-4" />
                  Tasks, photos and costs checked?
                </p>
              )}
            </Section>
          )}

          <div className="border-border flex flex-col gap-3 border-t px-5 py-4 sm:flex-row sm:items-center sm:justify-end sm:px-6">
            {error && Object.keys(error.fieldErrors).length === 0 && (
              <div className="sm:mr-auto">
                <Alert>{error.message}</Alert>
              </div>
            )}
            <LinkButton to={caseDetailPath(c.id)} variant="ghost">
              Cancel
            </LinkButton>
            <Button type="submit" variant="primary" loading={saving}>
              {mode === 'approve' ? 'Approve and assign' : 'Save changes'}
            </Button>
          </div>
        </Card>

        <div className="flex flex-col gap-6">
          <Card>
            <CardHeader title="Reported" aside={formatDateTime(c.submittedAt)} />
            <IconLine
              icon={c.isPreventive ? 'calendar' : 'compose'}
              label="Reported by"
              className="text-sm"
            >
              {c.requester?.fullName ?? (c.isPreventive ? 'Maintenance plan' : '—')}
            </IconLine>
            {c.photos.length > 0 && (
              <div className="mt-3 flex flex-wrap gap-2">
                {c.photos
                  .filter((p) => p.kind === 'report')
                  .map((p) => (
                    <a key={p.id} href={p.url} target="_blank" rel="noreferrer">
                      <img
                        src={p.url}
                        alt="Reported"
                        className="border-border h-20 w-28 rounded-lg border object-cover"
                      />
                    </a>
                  ))}
              </div>
            )}
          </Card>
        </div>
      </form>
      <ReassignDialog caseDetail={c} open={reassigning} onClose={() => setReassigning(false)} />
    </div>
  )
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="border-border flex flex-col gap-4 border-t p-5 first:border-t-0 sm:p-6">
      <h2 className="text-section font-semibold">{title}</h2>
      {children}
    </section>
  )
}

/** ISO (UTC) -> the value of a datetime-local input in the viewer's time zone. */
function toLocalInput(iso: string | null): string {
  if (!iso) return ''
  const d = new Date(iso)
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

/** datetime-local value (viewer's time zone) -> ISO, or null when empty. */
function fromLocalInput(value: string): string | null {
  return value ? new Date(value).toISOString() : null
}

/** Like fromLocalInput, but null for a value that is not a whole date and time yet (no throw while typing). */
function isoOrNull(value: string): string | null {
  const d = value ? new Date(value) : null
  return d && !Number.isNaN(d.getTime()) ? d.toISOString() : null
}
