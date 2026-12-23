import { zodResolver } from '@hookform/resolvers/zod'
import { useState, type ReactNode } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useParams, useSearchParams } from 'react-router'
import { BackLink } from '@/app/BackLink'
import { useKeptState } from '@/shared/utils/trail'
import {
  caseDetailPath,
  paths,
  planEditPath,
  planTriggerNewPath,
  planTriggerPath,
} from '@/app/paths'
import { FINAL_STATUSES, StatusBadge } from '@/features/cases'
import { TreePill, TreeTile } from '@/features/facilities'
import {
  Alert,
  Badge,
  Button,
  Card,
  CardHeader,
  ConfirmDialog,
  Dialog,
  DialogActions,
  EmptyBlock,
  ErrorBlock,
  FilterSelect,
  Icon,
  LinkButton,
  LoadingBlock,
  PageHeader,
  SearchInput,
  SortHeader,
  sortRows,
  Tabs,
  TextArea,
  useTableSort,
} from '@/shared/ui'
import { errorText } from '@/lib/api-error'
import { formatDate, formatDateTime } from '@/shared/utils/format'
import { maintenanceApi } from '../api'
import { PlanStatusBadge } from '../components/PlanStatusBadge'
import { assetTypeIcon, URGENCY_TONE } from '../look'
import { useMaintenanceMutation, usePlan, usePlanWorkOrders } from '../hooks'
import { rejectPlanSchema, type RejectPlanValues } from '../schemas'
import {
  everyListText,
  everyShort,
  everyText,
  URGENCY_LABELS,
  type PlanAction,
  type PlanDetail,
  type PlanTrigger,
} from '../types'

type Tab = 'details' | 'triggers' | 'work-orders'

/**
 * PM-03 One plan, like UpKeep: the plan (title, description, dates), its triggers as a list (meeting note 01/12: each
 * opens on its own page, with its checklist and assets) and every work order it made, each on its own tab.
 */
export function PlanDetailPage() {
  const id = Number(useParams().id)
  const plan = usePlan(id)
  if (plan.isPending) return <LoadingBlock rows={6} />
  if (plan.error)
    return (
      <ErrorBlock
        what="the plan"
        message={plan.error.message}
        onRetry={() => void plan.refetch()}
      />
    )
  return <PlanView p={plan.data} />
}

type Confirm = Extract<PlanAction, 'approve' | 'pause' | 'resume' | 'archive'>

const CONFIRMS: Record<Confirm, { title: string; text: string; label: string }> = {
  approve: {
    title: 'Approve plan',
    text: 'Work orders start from now. Due days already past are skipped.',
    label: 'Approve',
  },
  pause: {
    title: 'Pause plan',
    text: 'No new work orders while paused.',
    label: 'Pause',
  },
  resume: {
    title: 'Resume plan',
    text: 'Missed due days are skipped.',
    label: 'Resume',
  },
  archive: {
    title: 'Archive plan',
    text: 'For good: no more edits or work orders. To stop for a while, pause instead.',
    label: 'Archive',
  },
}

function PlanView({ p }: { p: PlanDetail }) {
  const [params, setParams] = useSearchParams()
  const tab: Tab =
    (['triggers', 'work-orders'] as const).find((t) => t === params.get('tab')) ?? 'details'
  const [confirm, setConfirm] = useState<Confirm | null>(null)
  const [rejecting, setRejecting] = useState(false)
  // The version on screen when the dialog opened: that is the plan the manager says yes or no to.
  const [seen, setSeen] = useState(p.version)
  const approve = useMaintenanceMutation(maintenanceApi.approve)
  const pause = useMaintenanceMutation(maintenanceApi.pause)
  const resume = useMaintenanceMutation(maintenanceApi.resume)
  const archive = useMaintenanceMutation(maintenanceApi.archive)
  const mutations = { approve, pause, resume, archive }
  const can = (a: PlanAction) => p.allowedActions.includes(a)
  const running = confirm ? mutations[confirm] : null
  const open = (c: Confirm) => (mutations[c].reset(), setSeen(p.version), setConfirm(c))

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        above={<BackLink to={paths.plans} label="Maintenance plans" />}
        title={p.name}
        description={
          <span className="flex flex-wrap items-center gap-1.5">
            <TreePill icon="building" value={p.buildingName} label="Building" />
            <TreePill icon="clock" value={everyShort(p.every)} label={everyListText(p.every)} />
            <TreePill icon="box" value={p.assetCount} label="Assets" />
            {p.nextDueDate && (
              <TreePill icon="calendar" value={formatDate(p.nextDueDate)} label="Next due" />
            )}
          </span>
        }
        actions={
          <>
            {can('archive') && (
              <Button variant="danger" onClick={() => open('archive')}>
                Archive
              </Button>
            )}
            {can('reject') && (
              <Button variant="secondary" onClick={() => (setSeen(p.version), setRejecting(true))}>
                Reject
              </Button>
            )}
            {can('pause') && (
              <Button variant="secondary" onClick={() => open('pause')}>
                Pause
              </Button>
            )}
            {can('edit') && (
              <LinkButton variant={p.expired ? 'primary' : 'secondary'} to={planEditPath(p.id)}>
                {p.expired ? 'Extend' : 'Edit plan'}
              </LinkButton>
            )}
            {can('resume') && (
              <Button variant="primary" onClick={() => open('resume')}>
                Resume
              </Button>
            )}
            {can('approve') && (
              <Button variant="primary" onClick={() => open('approve')}>
                Approve
              </Button>
            )}
          </>
        }
      />

      {p.status === 'rejected' && p.rejectReason && (
        <Alert tone="info">
          Rejected{p.approvingManager && ` by ${p.approvingManager.fullName}`}: {p.rejectReason}
        </Alert>
      )}
      {p.status === 'pending_approval' && <Alert tone="info">Waiting for the manager.</Alert>}
      {p.expired && (
        <Alert tone="info">Past its end date.{can('edit') && ' Extend to keep it running.'}</Alert>
      )}
      {p.status === 'archived' && (
        <Alert tone="info">Archived {formatDateTime(p.archivedAt)}.</Alert>
      )}

      <Tabs
        items={[
          { value: 'details', label: 'Details' },
          { value: 'triggers', label: 'Triggers', count: p.triggers.length },
          { value: 'work-orders', label: 'Work orders', count: p.workOrderCount },
        ]}
        value={tab}
        onChange={(v) => setParams(v === 'details' ? {} : { tab: v }, { replace: true })}
      />

      {tab === 'details' && <DetailsTab p={p} />}
      {tab === 'triggers' && <TriggersTab p={p} canEdit={can('edit')} />}
      {tab === 'work-orders' && <WorkOrdersTab p={p} />}

      {confirm && running && (
        <ConfirmDialog
          open
          onClose={() => setConfirm(null)}
          title={CONFIRMS[confirm].title}
          description={CONFIRMS[confirm].text}
          confirmLabel={CONFIRMS[confirm].label}
          loading={running.isPending}
          error={running.error ? errorText(running.error) : undefined}
          onConfirm={() =>
            running.mutate({ id: p.id, version: seen }, { onSuccess: () => setConfirm(null) })
          }
        />
      )}
      {rejecting && (
        <Dialog
          open
          onClose={() => setRejecting(false)}
          title="Reject plan"
          description="Say what to change."
        >
          <RejectForm planId={p.id} version={seen} onDone={() => setRejecting(false)} />
        </Dialog>
      )}
    </div>
  )
}

function DetailsTab({ p }: { p: PlanDetail }) {
  return (
    <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
      <Card>
        <CardHeader title="Plan" aside={p.buildingName} />
        <dl className="flex flex-col gap-3 text-sm">
          <Row label="Runs">
            {formatDate(p.startDate)} – {p.endDate ? formatDate(p.endDate) : 'no end'}
          </Row>
          <Row label="Triggers">{p.triggers.length}</Row>
          <Row label="Assets">{p.assetCount}</Row>
          <Row label="Auto-add">
            <span className="inline-flex items-center gap-1.5">
              {p.autoAddAssets && <Icon name="auto" className="text-accent size-3.5" />}
              {p.autoAddAssets ? 'On' : 'Off'}
            </span>
          </Row>
        </dl>
        {p.description && (
          <div className="border-rule mt-4 border-t pt-4 text-sm">
            <div className="text-muted mb-1 text-xs">Description</div>
            <p className="whitespace-pre-line">{p.description}</p>
          </div>
        )}
      </Card>
      <Card>
        <CardHeader
          title="Status"
          aside={<PlanStatusBadge status={p.status} expired={p.expired} />}
        />
        <dl className="flex flex-col gap-3 text-sm">
          <Row label="Made by">{p.staff.fullName}</Row>
          {p.approvingManager && (
            <Row label={p.status === 'rejected' ? 'Rejected by' : 'Approved by'}>
              {p.approvingManager.fullName}
            </Row>
          )}
          <Row label="Created">{formatDate(p.createdAt)}</Row>
          <Row label="Last run">{formatDateTime(p.lastTriggered)}</Row>
          {p.lastPaused && <Row label="Last paused">{formatDateTime(p.lastPaused)}</Row>}
          {p.archivedAt && <Row label="Archived">{formatDateTime(p.archivedAt)}</Row>}
        </dl>
      </Card>
    </div>
  )
}

/** Meeting note 01/12: the triggers as a list first; each opens on its own page. */
function TriggersTab({ p, canEdit }: { p: PlanDetail; canEdit: boolean }) {
  return (
    <div className="flex flex-col gap-4">
      {canEdit && (
        <div>
          <LinkButton variant="secondary" to={planTriggerNewPath(p.id)}>
            <Icon name="plus" className="size-4" />
            Add trigger
          </LinkButton>
        </div>
      )}
      <ul className="border-border rounded-card divide-rule divide-y border">
        {p.triggers.map((t, i) => (
          <TriggerRow key={t.id} planId={p.id} trigger={t} index={i + 1} />
        ))}
      </ul>
    </div>
  )
}

function TriggerRow({
  planId,
  trigger: t,
  index,
}: {
  planId: number
  trigger: PlanTrigger
  index: number
}) {
  const autoAdded = t.assets.filter((a) => a.autoAdded).length
  const tone = URGENCY_TONE[t.priority]
  return (
    <li>
      <Link
        to={planTriggerPath(planId, t.id)}
        title={`Trigger ${index} · ${t.checklistName}`}
        className="hover:bg-raised group flex min-h-16 flex-wrap items-center gap-3 px-4 py-2 text-sm transition-colors"
      >
        <TreeTile icon={assetTypeIcon(t.assetTypeName)} />
        <span className="flex min-w-0 flex-1 items-center gap-2">
          <span className="text-ink truncate font-medium underline-offset-2 group-hover:underline">
            {t.assetTypeName}
          </span>
          {tone && <Badge tone={tone}>{URGENCY_LABELS[t.priority]}</Badge>}
          {t.expired && <Badge tone="warning">Ended</Badge>}
        </span>
        <span className="flex flex-wrap items-center gap-1.5">
          <TreePill
            icon="clock"
            value={everyShort([t])}
            label={everyText(t.frequency, t.frequencyType)}
          />
          <TreePill icon="checklist" value={t.checklistItems} label="Checklist items" />
          <TreePill icon="box" value={t.assets.length} label="Assets" />
          {autoAdded > 0 && (
            <TreePill icon="auto" value={autoAdded} label="Assets added automatically" />
          )}
          {!t.expired && t.nextDueDate && (
            <TreePill icon="calendar" value={formatDate(t.nextDueDate)} label="Next due" />
          )}
        </span>
        <Icon name="chevron" className="text-muted size-4" />
      </Link>
    </li>
  )
}

type WorkOrderSort = 'code' | 'asset' | 'status' | 'due'

/** The whole history of the work orders the plan made (UpKeep's "Work Orders" tab), with search, filters and sort. */
function WorkOrdersTab({ p }: { p: PlanDetail }) {
  const workOrders = usePlanWorkOrders(p.id)
  const [search, setSearch] = useKeptState('search', '')
  const [state, setState] = useKeptState<'' | 'open' | 'finished'>('state', '')
  const [trigger, setTrigger] = useKeptState('trigger', '')
  const { sort, toggle } = useTableSort<WorkOrderSort>({ key: 'due', dir: 'desc' })
  const triggerNo = new Map(p.triggers.map((t, i) => [t.id, i + 1]))
  const words = search.trim().toLowerCase()
  const rows = sortRows(
    (workOrders.data ?? []).filter(
      (w) =>
        (!words ||
          w.code.toLowerCase().includes(words) ||
          w.assetName.toLowerCase().includes(words)) &&
        (state === '' || FINAL_STATUSES.includes(w.status) === (state === 'finished')) &&
        (trigger === '' || String(w.triggerId) === trigger),
    ),
    sort,
    {
      code: (w) => w.id,
      asset: (w) => w.assetName,
      status: (w) => w.status,
      due: (w) => w.dueAt,
    },
  )

  if (workOrders.isPending) return <LoadingBlock rows={5} />
  if (workOrders.error)
    return (
      <ErrorBlock
        what="the work orders"
        message={workOrders.error.message}
        onRetry={() => void workOrders.refetch()}
      />
    )

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center gap-2">
        <SearchInput
          label="Search work orders"
          placeholder="Code or asset"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <FilterSelect
          label="State"
          value={state}
          onChange={(e) => setState(e.target.value as typeof state)}
        >
          <option value="">All</option>
          <option value="open">Open</option>
          <option value="finished">Finished</option>
        </FilterSelect>
        {p.triggers.length > 1 && (
          <FilterSelect
            label="Trigger"
            value={trigger}
            onChange={(e) => setTrigger(e.target.value)}
          >
            <option value="">All</option>
            {p.triggers.map((t, i) => (
              <option key={t.id} value={t.id}>
                {i + 1} · {t.assetTypeName}
              </option>
            ))}
          </FilterSelect>
        )}
      </div>
      {rows.length === 0 ? (
        <EmptyBlock>
          {workOrders.data.length === 0 ? 'No work orders yet.' : 'Nothing matches.'}
        </EmptyBlock>
      ) : (
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-border text-muted border-b text-xs">
              <SortHeader sortKey="code" sort={sort} onSort={toggle}>
                Work order
              </SortHeader>
              <SortHeader sortKey="asset" sort={sort} onSort={toggle}>
                Asset
              </SortHeader>
              <th className="hidden h-9 pr-4 font-normal md:table-cell">Technician</th>
              <SortHeader sortKey="status" sort={sort} onSort={toggle}>
                Status
              </SortHeader>
              <SortHeader sortKey="due" sort={sort} onSort={toggle} align="right" className="pr-0">
                Due
              </SortHeader>
            </tr>
          </thead>
          <tbody>
            {rows.map((w) => (
              <tr key={w.id} className="border-rule border-b align-top last:border-0">
                <td
                  className="py-3 pr-4 whitespace-nowrap"
                  title={
                    p.triggers.length > 1 ? `Trigger ${triggerNo.get(w.triggerId)}` : undefined
                  }
                >
                  <Link
                    to={caseDetailPath(w.id)}
                    className="font-mono text-xs underline underline-offset-2"
                  >
                    {w.code}
                  </Link>
                </td>
                <td className="py-3 pr-4">{w.assetName}</td>
                <td className="hidden py-3 pr-4 md:table-cell">
                  {w.technicianName ?? <span className="text-muted">—</span>}
                </td>
                <td className="py-3 pr-4">
                  <StatusBadge status={w.status} />
                </td>
                <td
                  className="py-3 text-right whitespace-nowrap tabular-nums"
                  title={w.closedAt ? `Closed ${formatDate(w.closedAt)}` : undefined}
                >
                  {formatDate(w.dueAt)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}

function RejectForm({
  planId,
  version,
  onDone,
}: {
  planId: number
  version: number
  onDone: () => void
}) {
  const reject = useMaintenanceMutation(maintenanceApi.reject)
  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<RejectPlanValues>({
    resolver: zodResolver(rejectPlanSchema),
    defaultValues: { reason: '' },
  })
  return (
    <form
      onSubmit={handleSubmit((v) =>
        reject.mutate({ id: planId, ...v, version }, { onSuccess: onDone }),
      )}
      noValidate
      className="flex flex-col gap-4"
    >
      <TextArea
        label="Reason *"
        placeholder="e.g. Make it quarterly"
        rows={3}
        error={errors.reason?.message}
        {...register('reason')}
      />
      {reject.error && <Alert>{errorText(reject.error)}</Alert>}
      <DialogActions>
        <Button variant="ghost" onClick={onDone}>
          Back
        </Button>
        <Button type="submit" variant="danger" loading={reject.isPending}>
          Reject
        </Button>
      </DialogActions>
    </form>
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
