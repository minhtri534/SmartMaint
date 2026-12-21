import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch, type FieldErrors, type UseFormRegister } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { paths, planDetailPath } from '@/app/paths'
import {
  Alert,
  Button,
  ErrorBlock,
  FormActions,
  FormSection,
  Icon,
  LinkButton,
  LoadingBlock,
  PageHeader,
  TextArea,
  TextField,
} from '@/shared/ui'
import { maintenanceApi } from '../api'
import { TriggerAssetRows, TriggerFields } from '../components/TriggerFields'
import {
  useAssetTypeOptions,
  useChecklists,
  useMaintenanceMutation,
  usePlan,
  usePlanAssets,
  useTechnicianOptions,
} from '../hooks'
import {
  NEW_TRIGGER,
  planSchema,
  rowsOutsidePlan,
  toTriggerRequest,
  triggerSchema,
  type PlanFormValues,
  type TriggerFormValues,
} from '../schemas'
import type {
  AssetTypeOption,
  Checklist,
  PlanDetail,
  PlanRequest,
  TechnicianOption,
} from '../types'

/**
 * PM-02 New / edit maintenance plan (Staff), like UpKeep. Meeting note 01/12 (decision 21): the plan only holds its
 * title, description, start and end date. A new plan also gets its first trigger (the maintenance of one asset
 * type); later triggers are added and edited on their own page. Editing the plan never shows the triggers.
 * Saving sends the plan to the building manager (E10); on a running plan, moving only the end date keeps it running.
 */
export function PlanFormPage() {
  const id = useParams().id
  return id === undefined ? <NewPlan /> : <EditPlan id={Number(id)} />
}

function NewPlan() {
  // The selects get their saved value only if their options exist when the form mounts: load the lists first.
  const types = useAssetTypeOptions()
  const checklists = useChecklists()
  const technicians = useTechnicianOptions()
  const failed = types.error ?? checklists.error ?? technicians.error
  if (failed)
    return (
      <ErrorBlock
        what="the plan form"
        message={failed.message}
        onRetry={() =>
          void Promise.all([types.refetch(), checklists.refetch(), technicians.refetch()])
        }
      />
    )
  if (!types.data || !checklists.data || !technicians.data) return <LoadingBlock rows={6} />
  return (
    <NewPlanForm types={types.data} checklists={checklists.data} technicians={technicians.data} />
  )
}

function NewPlanForm({
  types,
  checklists,
  technicians,
}: {
  types: AssetTypeOption[]
  checklists: Checklist[]
  technicians: TechnicianOption[]
}) {
  const navigate = useNavigate()
  const create = useMaintenanceMutation(maintenanceApi.createPlan)
  const plan = useForm<PlanFormValues>({
    resolver: zodResolver(planSchema),
    defaultValues: { name: '', description: '', startDate: '', endDate: '', autoAddAssets: true },
  })
  const trigger = useForm<TriggerFormValues>({
    resolver: zodResolver(triggerSchema),
    defaultValues: NEW_TRIGGER,
  })

  const assets = usePlanAssets(useWatch({ control: trigger.control, name: 'assetTypeId' }))

  // The plan's dates as they are typed: new asset rows start and end with them.
  const [planStart, planEnd] = useWatch({ control: plan.control, name: ['startDate', 'endDate'] })

  // Both forms are checked together; every asset row must lie inside the plan's dates.
  const onSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    void plan.handleSubmit(async (p) => {
      const ok = await trigger.trigger()
      if (!ok) return
      const t = trigger.getValues()
      const outside = rowsOutsidePlan(t.rows, p.startDate, p.endDate)
      if (outside.length > 0) {
        outside.forEach((o) =>
          trigger.setError(`rows.${o.index}.${o.field}`, { message: o.message }),
        )
        return
      }
      create.mutate(
        { ...toPlanRequest(p), trigger: toTriggerRequest(t) },
        { onSuccess: (saved) => void navigate(planDetailPath(saved.id)) },
      )
    })()
    void trigger.trigger()
  }

  return (
    <form onSubmit={onSubmit} noValidate className="flex max-w-[1040px] flex-col gap-6">
      <PageHeader
        above={<BackLink to={paths.plans}>Maintenance plans</BackLink>}
        title="New maintenance plan"
        description="The building manager approves it before any work order is made. Add more triggers after saving."
      />
      <PlanSection register={plan.register} errors={plan.formState.errors} />
      <FormSection
        title="First trigger"
        description="The maintenance of one asset type: its checklist, how often and which assets. One work order per asset at each due day."
      >
        <TriggerFields form={trigger} types={types} checklists={checklists} />
      </FormSection>
      <FormSection
        wide
        title="Assets and locations"
        description="Choose the location, then its asset, and the dates. The technician opens once the row is complete; empty means you assign each work order."
      >
        <TriggerAssetRows
          form={trigger}
          technicians={technicians}
          assets={assets}
          planStart={planStart}
          planEnd={planEnd}
        />
      </FormSection>
      <FormActions error={create.error && <Alert>{create.error.message}</Alert>}>
        <LinkButton variant="ghost" to={paths.plans}>
          Back
        </LinkButton>
        <Button type="submit" variant="primary" loading={create.isPending}>
          Send for approval
        </Button>
      </FormActions>
    </form>
  )
}

function EditPlan({ id }: { id: number }) {
  const plan = usePlan(id)
  if (plan.error)
    return (
      <ErrorBlock
        what="the plan"
        message={plan.error.message}
        onRetry={() => void plan.refetch()}
      />
    )
  if (!plan.data) return <LoadingBlock rows={4} />
  return <EditPlanForm plan={plan.data} />
}

function EditPlanForm({ plan: p }: { plan: PlanDetail }) {
  const navigate = useNavigate()
  const save = useMaintenanceMutation(maintenanceApi.updatePlan)
  const approved = p.status === 'active' || p.status === 'paused'
  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<PlanFormValues>({
    resolver: zodResolver(planSchema),
    defaultValues: {
      name: p.name,
      description: p.description ?? '',
      startDate: p.startDate,
      endDate: p.endDate ?? '',
      autoAddAssets: p.autoAddAssets,
    },
  })

  return (
    <form
      onSubmit={handleSubmit((v) =>
        save.mutate(
          { id: p.id, ...toPlanRequest(v) },
          { onSuccess: () => void navigate(planDetailPath(p.id)) },
        ),
      )}
      noValidate
      className="flex max-w-[1040px] flex-col gap-6"
    >
      <PageHeader
        above={<BackLink to={planDetailPath(p.id)}>{p.name}</BackLink>}
        title={p.expired ? 'Extend or edit plan' : 'Edit plan'}
        description={
          approved
            ? 'Moving only the end date keeps the plan running. Any other change sends it back to the building manager. Triggers are edited on their own page.'
            : 'The building manager approves it before any work order is made. Triggers are edited on their own page.'
        }
      />
      <PlanSection register={register} errors={errors} />
      <FormActions error={save.error && <Alert>{save.error.message}</Alert>}>
        <LinkButton variant="ghost" to={planDetailPath(p.id)}>
          Back
        </LinkButton>
        <Button type="submit" variant="primary" loading={save.isPending}>
          {approved ? 'Save' : 'Send for approval'}
        </Button>
      </FormActions>
    </form>
  )
}

/** The plan's own fields. */
function PlanSection({
  register,
  errors,
}: {
  register: UseFormRegister<PlanFormValues>
  errors: FieldErrors<PlanFormValues>
}) {
  return (
    <FormSection
      title="Plan"
      description="What the plan is and when it runs. Every trigger works inside these dates."
    >
      <div className="flex flex-col gap-4">
        <TextField
          label="Title *"
          placeholder="e.g. Split AC service · Tower A"
          hint="Work orders are titled “Preventive: title”."
          error={errors.name?.message}
          {...register('name')}
        />
        <TextArea
          label="Description"
          placeholder="e.g. Ask the tenant before entering; bring spare filters."
          rows={2}
          hint="Copied into every work order for the technician."
          error={errors.description?.message}
          {...register('description')}
        />
        <div className="grid gap-4 sm:grid-cols-2">
          <TextField
            label="Start date *"
            type="date"
            error={errors.startDate?.message}
            {...register('startDate')}
          />
          <TextField
            label="End date"
            type="date"
            hint="Empty: no end. Move it later to extend."
            error={errors.endDate?.message}
            {...register('endDate')}
          />
        </div>
        {/* Council 21/12 (comment 6): new assets of the plan's types join it on their own. */}
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" className="accent-primary size-4" {...register('autoAddAssets')} />
          <Icon name="auto" className="text-accent size-4" />
          Auto-add new assets
        </label>
      </div>
    </FormSection>
  )
}

function BackLink({ to, children }: { to: string; children: React.ReactNode }) {
  // the same back link as every other page ("‹ Cases"), not a bold ghost button
  return (
    <Link to={to} className="hover:text-ink inline-flex items-center gap-1">
      <Icon name="back" className="size-3.5" />
      {children}
    </Link>
  )
}

function toPlanRequest(v: PlanFormValues): PlanRequest {
  return {
    name: v.name.trim(),
    description: v.description.trim() === '' ? null : v.description.trim(),
    startDate: v.startDate,
    endDate: v.endDate === '' ? null : v.endDate,
    autoAddAssets: v.autoAddAssets,
  }
}
