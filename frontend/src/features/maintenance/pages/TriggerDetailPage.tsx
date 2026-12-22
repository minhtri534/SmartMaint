import { useState, type ReactNode } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { planDetailPath, planTriggerEditPath } from '@/app/paths'
import { TreeDot, TreePill, TreeTile } from '@/features/facilities'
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
import { cn } from '@/shared/utils/cn'
import { formatDate } from '@/shared/utils/format'
import { maintenanceApi } from '../api'
import { AutoAddedMark } from '../components/AutoAddedMark'
import { assetTypeIcon, URGENCY_TONE } from '../look'
import { useMaintenanceMutation, usePlan } from '../hooks'
import {
  everyShort,
  everyText,
  URGENCY_LABELS,
  type PlanAsset,
  type PlanDetail,
  type PlanTrigger,
} from '../types'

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
  if (!trigger) return <Alert>This trigger is no longer in the plan.</Alert>
  return <TriggerView p={plan.data} t={trigger} />
}

function TriggerView({ p, t }: { p: PlanDetail; t: PlanTrigger }) {
  const navigate = useNavigate()
  const [deleting, setDeleting] = useState(false)
  const [seen, setSeen] = useState(p.version) // on screen when the dialog opened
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
        title={`Trigger ${index} · ${t.assetTypeName}`}
        description={
          <span className="flex flex-wrap items-center gap-1.5">
            <TreePill
              icon="clock"
              value={everyShort([t])}
              label={everyText(t.frequency, t.frequencyType)}
            />
            <TreePill icon="box" value={t.assets.length} label="Assets" />
            <TreePill icon="list" value={t.workOrderCount} label="Work orders" />
            {t.nextDueDate && (
              <TreePill icon="calendar" value={formatDate(t.nextDueDate)} label="Next due" />
            )}
          </span>
        }
        actions={
          canEdit && (
            <>
              {canDelete && (
                <Button
                  variant="danger"
                  onClick={() => (remove.reset(), setSeen(p.version), setDeleting(true))}
                >
                  <Icon name="close" className="size-4" />
                  Delete
                </Button>
              )}
              <LinkButton variant="secondary" to={planTriggerEditPath(p.id, t.id)}>
                <Icon name="compose" className="size-4" />
                Edit
              </LinkButton>
            </>
          )
        }
      />
      {t.expired && <Alert tone="info">Past the plan's end date.</Alert>}

      <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
        <Card>
          <CardHeader title="Assets" aside={`${t.assets.length}`} />
          {/* Leader 01/12: each asset row has its own dates and technician (like UpKeep); look E 21/12. */}
          <AssetList assets={t.assets} />
        </Card>
        <Card>
          <CardHeader
            title="Maintenance"
            aside={t.expired ? <Badge tone="warning">Ended</Badge> : undefined}
          />
          <div className="mb-4 flex items-center gap-3">
            <TreeTile icon={assetTypeIcon(t.assetTypeName)} />
            <span className="min-w-0 flex-1 truncate font-medium">{t.assetTypeName}</span>
            {URGENCY_TONE[t.priority] && (
              <Badge tone={URGENCY_TONE[t.priority]!}>{URGENCY_LABELS[t.priority]}</Badge>
            )}
          </div>
          <dl className="flex flex-col gap-3 text-sm">
            <Row label="Checklist">
              <span className="inline-flex items-center gap-1.5">
                {t.checklistName}
                <TreePill icon="list" value={t.checklistItems} label="Items" />
              </span>
            </Row>
            {!URGENCY_TONE[t.priority] && <Row label="Urgency">{URGENCY_LABELS[t.priority]}</Row>}
            <Row label="Hours">{t.estimatedHours ? `${t.estimatedHours} h` : '—'}</Row>
            <Row label="Repeats">{everyText(t.frequency, t.frequencyType)}</Row>
            <Row label="Starts">{formatDate(t.startDate)}</Row>
            <Row label="Made ahead">
              {t.leadDays} {t.leadDays === 1 ? 'day' : 'days'}
            </Row>
          </dl>
        </Card>
      </div>

      <ConfirmDialog
        open={deleting}
        onClose={() => setDeleting(false)}
        title="Delete trigger"
        description="Its assets leave the plan; the plan goes back for approval."
        confirmLabel="Delete"
        loading={remove.isPending}
        error={remove.error?.message}
        onConfirm={() =>
          remove.mutate(
            { id: p.id, triggerId: t.id, version: seen },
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

/** The assets of a trigger, look E: a dot, the name, a few pills; long lists show 8, then "+N more". */
function AssetList({ assets }: { assets: PlanAsset[] }) {
  const [all, setAll] = useState(false)
  const shown = all ? assets : assets.slice(0, 8)
  return (
    <>
      <ul className="divide-rule -mt-2 divide-y">
        {shown.map((a) => (
          <li
            key={a.assetId}
            title={`${formatDate(a.startDate)} – ${a.endDate ? formatDate(a.endDate) : 'plan end'} · last made ${formatDate(a.lastDueDate)}`}
            className="flex min-h-12 flex-wrap items-center gap-x-3 gap-y-1 py-2 text-sm"
          >
            <TreeDot
              tone={a.isRetired ? 'alert' : 'ok'}
              label={a.isRetired ? 'Retired, skipped' : 'In plan'}
            />
            <span className="flex min-w-0 flex-1 items-center gap-1.5">
              <span className={cn('truncate font-medium', a.isRetired && 'line-through')}>
                {a.assetName}
              </span>
              {a.autoAdded && <AutoAddedMark />}
            </span>
            <span className="flex flex-wrap items-center gap-1.5">
              <TreePill icon="door" value={a.roomName} label="Room" />
              <TreePill icon="wrench" value={a.technician?.fullName ?? '—'} label="Technician" />
              <TreePill icon="calendar" value={formatDate(a.nextDueDate)} label="Next due" />
            </span>
          </li>
        ))}
      </ul>
      {assets.length > 8 && (
        <button
          type="button"
          onClick={() => setAll((v) => !v)}
          className="text-accent-ink min-h-10 text-left text-sm font-semibold"
        >
          {all ? 'Less' : `+${assets.length - 8} more`}
        </button>
      )}
    </>
  )
}
