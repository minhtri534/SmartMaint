import { useState, type ReactNode } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { planDetailPath, planTriggerEditPath } from '@/app/paths'
import {
  Alert,
  Badge,
  Button,
  Card,
  CardHeader,
  ConfirmDialog,
  ErrorBlock,
  Icon,
  LinkButton,
  LoadingBlock,
  PageHeader,
} from '@/shared/ui'
import { formatDate } from '@/shared/utils/format'
import { maintenanceApi } from '../api'
import { AutoAddedMark } from '../components/AutoAddedMark'
import { useMaintenanceMutation, usePlan } from '../hooks'
import { everyText, URGENCY_LABELS, type PlanDetail, type PlanTrigger } from '../types'

/**
 * One trigger of a plan (meeting note 01/12): the plan's Triggers tab lists them, this page shows one: its checklist,
 * urgency, schedule and its assets as a vertical list, with Edit and Delete for the staff.
 */
export function TriggerDetailPage() {
  const params = useParams()
  const plan = usePlan(Number(params.id))
  if (plan.isPending) return <LoadingBlock rows={6} />
  if (plan.error)
    return (
      <ErrorBlock
        what="the plan"
        message={plan.error.message}
        onRetry={() => void plan.refetch()}
      />
    )
  const trigger = plan.data.triggers.find((t) => t.id === Number(params.triggerId))
  if (!trigger)
    return <Alert>This trigger is not part of the plan any more. Go back to the plan.</Alert>
  return <TriggerView p={plan.data} t={trigger} />
}

function TriggerView({ p, t }: { p: PlanDetail; t: PlanTrigger }) {
  const navigate = useNavigate()
  const [deleting, setDeleting] = useState(false)
  const remove = useMaintenanceMutation(maintenanceApi.deleteTrigger)
  const index = p.triggers.indexOf(t) + 1
  const canEdit = p.allowedActions.includes('edit')
  // A trigger that made work orders stays (they point at it), and a plan keeps at least one.
  const canDelete = canEdit && t.workOrderCount === 0 && p.triggers.length > 1

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        above={
          <Link
            to={`${planDetailPath(p.id)}?tab=triggers`}
            className="hover:text-ink inline-flex items-center gap-1"
          >
            <Icon name="back" className="size-3.5" />
            {p.name}
          </Link>
        }
        title={`Trigger ${index} · ${everyText(t.frequency, t.frequencyType)}`}
        description={`${t.checklistName} · ${t.assets.length} ${t.assets.length === 1 ? 'asset' : 'assets'}`}
        actions={
          canEdit && (
            <>
              {canDelete && (
                <Button variant="danger" onClick={() => (remove.reset(), setDeleting(true))}>
                  Delete
                </Button>
              )}
              <LinkButton variant="secondary" to={planTriggerEditPath(p.id, t.id)}>
                Edit
              </LinkButton>
            </>
          )
        }
      />
      {t.expired && (
        <Alert tone="info">
          The plan has passed its end date: this trigger makes no work order.
        </Alert>
      )}

      <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
        <Card>
          <CardHeader title="Assets and locations" aside={`${t.assets.length}`} />
          {/* Leader 01/12: each asset row has its own dates and technician (like UpKeep). */}
          <ul className="divide-rule -mt-2 divide-y">
            {t.assets.map((a) => (
              <li key={a.assetId} className="flex flex-col gap-0.5 py-3 text-sm">
                <div className="flex items-baseline justify-between gap-3">
                  <span className="flex items-center gap-1.5 font-medium">
                    {a.assetName}
                    {a.autoAdded && <AutoAddedMark />}
                  </span>
                  <span className="text-muted text-[13px] tabular-nums">
                    {formatDate(a.startDate)} – {a.endDate ? formatDate(a.endDate) : 'plan end'}
                  </span>
                </div>
                <div className="text-muted text-[13px]">
                  {a.roomName} · {a.technician?.fullName ?? 'Staff assigns'}
                  {a.isRetired && ' · retired, skipped'}
                </div>
                <div className="text-muted text-[13px] tabular-nums">
                  last made {formatDate(a.lastDueDate)} ·{' '}
                  <span className="text-ink">next due {formatDate(a.nextDueDate)}</span>
                </div>
              </li>
            ))}
          </ul>
        </Card>
        <Card>
          <CardHeader
            title="Maintenance"
            aside={t.expired ? <Badge tone="warning">Past the end date</Badge> : undefined}
          />
          <dl className="flex flex-col gap-3 text-sm">
            <Row label="Asset type">{t.assetTypeName}</Row>
            <Row label="Checklist">
              {t.checklistName} ({t.checklistItems} {t.checklistItems === 1 ? 'item' : 'items'})
            </Row>
            <Row label="Urgency">{URGENCY_LABELS[t.priority]}</Row>
            <Row label="Estimated">
              {t.estimatedHours ? `${t.estimatedHours} h per asset` : '—'}
            </Row>
            <Row label="Repeats">{everyText(t.frequency, t.frequencyType)}</Row>
            <Row label="First start">{formatDate(t.startDate)}</Row>
            <Row label="Made ahead">
              {t.leadDays} {t.leadDays === 1 ? 'day' : 'days'} before due
            </Row>
            <Row label="Next due">{formatDate(t.nextDueDate)}</Row>
            <Row label="Work orders">{t.workOrderCount}</Row>
          </dl>
        </Card>
      </div>

      <ConfirmDialog
        open={deleting}
        onClose={() => setDeleting(false)}
        title="Delete trigger"
        description="Its assets are no longer maintained by this plan. The plan goes back to the building manager for approval."
        confirmLabel="Delete"
        loading={remove.isPending}
        error={remove.error?.message}
        onConfirm={() =>
          remove.mutate(
            { id: p.id, triggerId: t.id },
            { onSuccess: () => void navigate(`${planDetailPath(p.id)}?tab=triggers`) },
          )
        }
      />
    </div>
  )
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-baseline justify-between gap-3">
      <dt className="text-muted">{label}</dt>
      <dd className="text-right">{children}</dd>
    </div>
  )
}
