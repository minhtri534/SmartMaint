import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect } from 'react'
import { useForm, useWatch } from 'react-hook-form'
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
  locationKey,
  NEW_TRIGGER,
  newRow,
  rowsOutsidePlan,
  toTriggerRequest,
  triggerSchema,
  type TriggerFormValues,
} from '../schemas'
import type {
  AssetTypeOption,
  Checklist,
  PlanDetail,
  PlanTrigger,
  TechnicianOption,
} from '../types'

/**
 * New / edit trigger of a plan (Staff). Meeting note 01/12: triggers are edited apart from the plan. Saving sends the
 * plan back to the building manager for approval (E10).
 */
export function TriggerFormPage() {
  const params = useParams()
  const plan = usePlan(Number(params.id))
  const types = useAssetTypeOptions()
  const checklists = useChecklists()
  const technicians = useTechnicianOptions()
  const failed = plan.error ?? types.error ?? checklists.error ?? technicians.error
  if (failed)
    return (
      <ErrorBlock
        what="the trigger form"
        message={failed.message}
        onRetry={() =>
          void Promise.all([
            plan.refetch(),
            types.refetch(),
            checklists.refetch(),
            technicians.refetch(),
          ])
        }
      />
    )
  if (!plan.data || !types.data || !checklists.data || !technicians.data)
    return <LoadingBlock rows={6} />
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
      types={types.data}
      checklists={checklists.data}
      technicians={technicians.data}
    />
  )
}

function TriggerForm({
  plan: p,
  trigger: t,
  types,
  checklists,
  technicians,
}: {
  plan: PlanDetail
  trigger: PlanTrigger | null
  types: AssetTypeOption[]
  checklists: Checklist[]
  technicians: TechnicianOption[]
}) {
  const navigate = useNavigate()
  const index = t ? p.triggers.indexOf(t) + 1 : p.triggers.length + 1
  const save = useMaintenanceMutation((body: ReturnType<typeof toTriggerRequest>) =>
    t
      ? maintenanceApi.updateTrigger({ id: p.id, triggerId: t.id, ...body })
      : maintenanceApi.addTrigger({ id: p.id, ...body }),
  )
  const form = useForm<TriggerFormValues>({
    resolver: zodResolver(triggerSchema),
    defaultValues: t
      ? {
          assetTypeId: String(t.assetTypeId),
          checklistId: String(t.checklistId),
          priority: t.priority,
          estimatedHours: t.estimatedHours ? String(t.estimatedHours) : '',
          frequency: String(t.frequency),
          frequencyType: t.frequencyType,
          leadDays: String(t.leadDays),
          // Rows saved before 01/12 have no end of their own: they ended with the plan.
          rows: t.assets.map((a) =>
            newRow(a.startDate, a.endDate ?? p.endDate ?? '', {
              assetId: String(a.assetId),
              technicianId: a.technician ? String(a.technician.id) : '',
            }),
          ),
        }
      : NEW_TRIGGER,
  })
  const { handleSubmit, setError, getValues, setValue } = form
  const assets = usePlanAssets(useWatch({ control: form.control, name: 'assetTypeId' }))

  // The saved rows know their asset, not its room key: fill the location once the assets are loaded.
  useEffect(() => {
    if (!assets.data) return
    getValues('rows').forEach((r, i) => {
      const asset = assets.data.find((a) => String(a.id) === r.assetId)
      if (r.location === '' && asset) setValue(`rows.${i}.location`, locationKey(asset))
    })
  }, [assets.data, getValues, setValue])

  // One asset, one trigger; one building per plan.
  const others = p.triggers.filter((x) => x !== t)
  const taken = others.flatMap((x) => x.assets.map((a) => a.assetId))

  return (
    <form
      onSubmit={handleSubmit((v) => {
        const outside = rowsOutsidePlan(v.rows, p.startDate, p.endDate ?? '')
        if (outside.length > 0) {
          outside.forEach((o) => setError(`rows.${o.index}.${o.field}`, { message: o.message }))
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
        description="The maintenance of one asset type: its checklist, how often and which assets. One work order per asset at each due day."
      >
        <TriggerFields form={form} types={types} checklists={checklists} />
      </FormSection>
      <FormSection
        wide
        title="Assets and locations"
        description="Choose the location, then its asset, and the dates. The technician opens once the row is complete; empty means you assign each work order."
      >
        <TriggerAssetRows
          form={form}
          technicians={technicians}
          assets={assets}
          takenAssetIds={taken}
          buildingId={others.length > 0 ? p.buildingId : undefined}
          planStart={p.startDate}
          planEnd={p.endDate ?? ''}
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
