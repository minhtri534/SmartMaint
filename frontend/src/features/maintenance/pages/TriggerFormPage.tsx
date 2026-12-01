import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { planDetailPath, planTriggerPath } from '@/app/paths'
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
} from '@/shared/ui'
import { formatDate } from '@/shared/utils/format'
import { maintenanceApi } from '../api'
import { TriggerFields } from '../components/TriggerFields'
import {
  useChecklists,
  useMaintenanceMutation,
  usePlan,
  usePlanAssets,
  useTechnicianOptions,
} from '../hooks'
import { NEW_TRIGGER, toTriggerRequest, triggerSchema, type TriggerFormValues } from '../schemas'
import type { Checklist, PlanDetail, PlanTrigger, TechnicianOption } from '../types'

/**
 * New / edit trigger of a plan (Staff). Meeting note 01/12: triggers are edited apart from the plan. Saving sends the
 * plan back to the building manager for approval (E10).
 */
export function TriggerFormPage() {
  const params = useParams()
  const plan = usePlan(Number(params.id))
  const checklists = useChecklists()
  const technicians = useTechnicianOptions()
  const failed = plan.error ?? checklists.error ?? technicians.error
  if (failed)
    return (
      <ErrorBlock
        what="the trigger form"
        message={failed.message}
        onRetry={() =>
          void Promise.all([plan.refetch(), checklists.refetch(), technicians.refetch()])
        }
      />
    )
  if (!plan.data || !checklists.data || !technicians.data) return <LoadingBlock rows={6} />
  const trigger =
    params.triggerId === undefined
      ? null
      : plan.data.triggers.find((t) => t.id === Number(params.triggerId))
  if (trigger === undefined)
    return <Alert>This trigger is not part of the plan any more. Go back to the plan.</Alert>
  return (
    <TriggerForm
      plan={plan.data}
      trigger={trigger}
      checklists={checklists.data}
      technicians={technicians.data}
    />
  )
}

function TriggerForm({
  plan: p,
  trigger: t,
  checklists,
  technicians,
}: {
  plan: PlanDetail
  trigger: PlanTrigger | null
  checklists: Checklist[]
  technicians: TechnicianOption[]
}) {
  const navigate = useNavigate()
  const assets = usePlanAssets()
  const index = t ? p.triggers.indexOf(t) + 1 : p.triggers.length + 1
  const save = useMaintenanceMutation((body: ReturnType<typeof toTriggerRequest>) =>
    t
      ? maintenanceApi.updateTrigger({ id: p.id, triggerId: t.id, ...body })
      : maintenanceApi.addTrigger({ id: p.id, ...body }),
  )
  const {
    register,
    control,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<TriggerFormValues>({
    resolver: zodResolver(triggerSchema),
    defaultValues: t
      ? {
          checklistId: String(t.checklistId),
          priority: t.priority,
          estimatedHours: t.estimatedHours ? String(t.estimatedHours) : '',
          frequency: String(t.frequency),
          frequencyType: t.frequencyType,
          leadDays: String(t.leadDays),
          startDate: t.startDate,
          technicianId: t.assets[0]?.technician ? String(t.assets[0].technician.id) : '',
          assetIds: t.assets.map((a) => String(a.assetId)),
        }
      : { ...NEW_TRIGGER, startDate: p.startDate },
  })
  // One asset, one trigger; one building per plan.
  const others = p.triggers.filter((x) => x !== t)
  const taken = others.flatMap((x) => x.assets.map((a) => a.assetId))

  return (
    <form
      onSubmit={handleSubmit((v) => {
        if (v.startDate < p.startDate || (p.endDate && v.startDate > p.endDate)) {
          setError('startDate', { message: 'Between the plan’s start and end dates.' })
          return
        }
        save.mutate(toTriggerRequest(v), {
          onSuccess: (saved) => {
            const savedTrigger = t ?? saved.triggers[saved.triggers.length - 1]
            void navigate(
              savedTrigger ? planTriggerPath(p.id, savedTrigger.id) : planDetailPath(p.id),
            )
          },
        })
      })}
      noValidate
      className="flex max-w-[1040px] flex-col gap-6"
    >
      <PageHeader
        above={
          <Link to={planDetailPath(p.id)} className="hover:text-ink inline-flex items-center gap-1">
            <Icon name="back" className="size-3.5" />
            {p.name}
          </Link>
        }
        title={t ? `Edit trigger ${index}` : 'New trigger'}
        description={`Saving sends the plan back to the building manager. The plan runs from ${formatDate(p.startDate)}${p.endDate ? ` to ${formatDate(p.endDate)}` : ', no end'}.`}
      />
      <FormSection
        title={`Trigger ${index}`}
        description="The maintenance of one kind of asset: its checklist, how often and which assets. One work order per asset at each due day."
      >
        <TriggerFields
          register={register}
          control={control}
          errors={errors}
          checklists={checklists}
          technicians={technicians}
          assets={assets}
          takenAssetIds={taken}
          buildingId={others.length > 0 ? p.buildingId : undefined}
        />
      </FormSection>
      <FormActions error={save.error && <Alert>{save.error.message}</Alert>}>
        <LinkButton variant="ghost" to={t ? planTriggerPath(p.id, t.id) : planDetailPath(p.id)}>
          Back
        </LinkButton>
        <Button type="submit" variant="primary" loading={save.isPending}>
          Save and send for approval
        </Button>
      </FormActions>
    </form>
  )
}
