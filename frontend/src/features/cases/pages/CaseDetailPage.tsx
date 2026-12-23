import { useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import { BackLink } from '@/app/BackLink'
import { caseDetailPath, paths, planDetailPath, resubmitPath } from '@/app/paths'
import type { Role } from '@/shared/types/role'
import { Alert, Button, Card, CardHeader, LinkButton, PageHeader, Tabs } from '@/shared/ui'
import { formatDateTime, formatVnd } from '@/shared/utils/format'
import { useAuth } from '@/features/auth'
import { FloorPlanButton } from '@/features/facilities/components/FloorPlan'
import { TreePill } from '@/features/facilities/components/TreeLook'
import { CaseActions } from '../components/CaseActions'
import { IconAction, IconLine } from '../components/CaseLook'
import { UrgencyText } from '../components/CaseBadges'
import { AddCostDialog } from '../components/dialogs/AddCostDialog'
import { EmergencyCard, IncidentReportCard } from '../components/EmergencyCard'
import { AssessmentCard, DecisionInfoCard } from '../components/OutsideWorkCards'
import { PhotoGallery, RejectionList, StatusTimeline } from '../components/CaseHistory'
import { SlaPanel } from '../components/SlaTrack'
import { StarsView } from '../components/Stars'
import { StatusPath } from '../components/StatusPath'
import { useCase } from '../hooks'
import { workedHoursNow } from '../work-hours'
import { FINAL_STATUSES, HOLD_REASON_LABELS, type Cost } from '../types'

const BACK: Partial<Record<Role, { to: string; label: string }>> = {
  customer: { to: paths.myRequests, label: 'My requests' },
  staff: { to: paths.cases, label: 'Cases' },
  manager: { to: paths.cases, label: 'All cases' },
  technician: { to: paths.workOrders, label: 'My work orders' },
}

/**
 * COM-08 Case detail for every role; for the technician it is also TEC-03 (work order).
 * Question: "Where is this case, who has it, and is it on time?" — the road through F3 on top, the
 * deadline as the largest figure on the right. What each role can press comes from the server (allowedActions).
 */
export function CaseDetailPage() {
  const id = Number(useParams().id)
  const { user } = useAuth()
  const query = useCase(id)
  const [editingCost, setEditingCost] = useState<Cost | null>(null)
  const [tab, setTab] = useState<'details' | 'history'>('details')
  const back = user ? BACK[user.role] : undefined

  const above = back && <BackLink to={back.to} label={back.label} />

  if (query.isPending) return <DetailSkeleton above={above} />
  // A failed refresh keeps the page (and an open dialog with what was typed): only a first load shows the error.
  if (query.isLoadingError) {
    return (
      <div className="flex flex-col gap-5">
        <PageHeader above={above} title="Case" />
        <div className="border-border rounded-card flex items-center justify-between gap-3 border px-4 py-3 text-sm">
          <span>{query.error.message}</span>
          <Button variant="ghost" onClick={() => void query.refetch()}>
            Retry
          </Button>
        </div>
      </div>
    )
  }

  const c = query.data
  const seesRejections = user?.role === 'staff' || user?.role === 'manager'
  // Meeting 07/11: how the work was done (tasks, assessment, costs) is for the building's
  // people only; the customer follows the status, the photos and the history.
  const seesWork = user?.role !== 'customer'
  // The last real status change: an update row (same status, e.g. a reassign, Leader 09/12) is not why it was reopened.
  const lastChange = c.history.findLast((h) => h.from !== h.to)
  // Meeting note 18/11: the customer reads the history in its own tab, so it never pushes the case down.
  const historyTab = user?.role === 'customer'
  const showDetails = !historyTab || tab === 'details'

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        above={above}
        title={c.title}
        description={
          <span className="flex flex-wrap items-center gap-x-2 gap-y-1">
            <span className="font-mono">{c.code}</span>
            <span>{c.serviceTypeName}</span>
            {c.isPreventive && (
              <TreePill icon="calendar" value="Preventive" label="Preventive maintenance" />
            )}
          </span>
        }
        actions={<CaseActions caseDetail={c} />}
      />

      <div className="border-border border-y py-4">
        <StatusPath c={c} />
      </div>

      {/* Meeting 07/11: a change of technician on taken work continues the case in a new one. */}
      {c.previousCase && (
        <Alert tone="info">
          Continues{' '}
          <Link
            to={caseDetailPath(c.previousCase.id)}
            className="font-mono underline underline-offset-2"
          >
            {c.previousCase.code}
          </Link>
          , with the earlier finished tasks.
        </Alert>
      )}
      {c.nextCase && (
        <Alert tone="info">
          Continued in{' '}
          <Link
            to={caseDetailPath(c.nextCase.id)}
            className="font-mono underline underline-offset-2"
          >
            {c.nextCase.code}
          </Link>
          .
        </Alert>
      )}
      {c.duplicateOf && (
        <Alert tone="info">
          Duplicate of{' '}
          <Link
            to={caseDetailPath(c.duplicateOf.id)}
            className="font-mono underline underline-offset-2"
          >
            {c.duplicateOf.code}
          </Link>
          . Not counted.
        </Alert>
      )}
      {c.emergency?.mergedInto && !c.duplicateOf && (
        <Alert tone="info">
          Same incident as{' '}
          <Link
            to={caseDetailPath(c.emergency.mergedInto.id)}
            className="font-mono underline underline-offset-2"
          >
            {c.emergency.mergedInto.code}
          </Link>
          {user?.role === 'customer' ? '. You will be told when it is fixed.' : '. Merged.'}
        </Alert>
      )}
      {c.isEmergencyFlow && user?.role === 'customer' && !FINAL_STATUSES.includes(c.status) && (
        <Alert>
          Anyone in danger? Call 114 (fire), 115 (ambulance) or the building hotline. The staff are
          alerted.
        </Alert>
      )}
      {c.isEmergencyFlow &&
        c.emergency &&
        !c.emergency.acknowledgedAt &&
        user?.role !== 'customer' && (
          <Alert tone="notice">
            Not acknowledged yet. Backup staff alerted at 10 min, manager at 30.
          </Alert>
        )}
      {c.status === 'rejected' && lastChange?.reason && (
        <Alert tone="info">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span>
              Rejected by {lastChange.by.fullName}: {lastChange.reason}
            </span>
            {user?.role === 'customer' && (
              <LinkButton to={resubmitPath(c.id)} variant="primary">
                Submit again
              </LinkButton>
            )}
          </div>
        </Alert>
      )}
      {c.hold && <Alert tone="info">On hold: {HOLD_REASON_LABELS[c.hold.reason]}.</Alert>}
      {c.notFixed && (
        <Alert tone="notice">
          <span title={formatDateTime(c.notFixed.reportedAt)}>
            Still not fixed: “{c.notFixed.reason}”
          </span>
        </Alert>
      )}
      {c.status === 'reopened' && lastChange?.reason && (
        <Alert>
          Reopened by {lastChange.by.fullName}: {lastChange.reason}
        </Alert>
      )}

      <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
        <div className="flex min-w-0 flex-col gap-6">
          {historyTab && (
            <Tabs
              items={[
                { value: 'details', label: 'Details' },
                { value: 'history', label: 'History', count: c.history.length },
              ]}
              value={tab}
              onChange={setTab}
            />
          )}
          {showDetails && (
            <>
              <Card>
                <CardHeader
                  title={c.isPreventive ? 'Work order' : 'Problem'}
                  aside={`${c.isPreventive ? 'Made' : 'Reported'} ${formatDateTime(c.submittedAt)}`}
                />
                <p className="max-w-[68ch] text-sm leading-6 whitespace-pre-line">
                  {c.description}
                </p>
                <div className="border-rule mt-5 grid gap-4 border-t pt-4 text-sm sm:grid-cols-2">
                  <IconLine icon="pin" label="Location">
                    {c.location.roomName}
                    <div className="text-muted text-xs">
                      {c.location.buildingName} · {c.location.floorName}
                    </div>
                    {/* Team note 23/12: the building's people see where the room is; the customer does not. */}
                    {seesWork && c.location.hasFloorPlan && (
                      <div className="mt-2">
                        <FloorPlanButton floorId={c.location.floorId} />
                      </div>
                    )}
                  </IconLine>
                  <IconLine icon="box" label="Asset">
                    <span className="flex flex-wrap items-center gap-2">
                      {c.asset?.name ?? <span className="text-muted">Not specified</span>}
                      {c.asset?.affectedQuantity != null && (
                        <TreePill
                          icon="bolt"
                          value={`${c.asset.affectedQuantity}/${c.asset.quantity}`}
                          label="Broken in the lot"
                        />
                      )}
                    </span>
                  </IconLine>
                </div>
                <div className="mt-5">
                  <PhotoGallery photos={c.photos} />
                </div>
              </Card>

              {seesWork && c.assessment && <AssessmentCard assessment={c.assessment} />}

              {c.costs && c.costs.length > 0 && (
                <Card>
                  <CardHeader
                    title="Costs"
                    aside={
                      <span className="text-ink text-sm font-semibold tabular-nums">
                        {formatVnd(c.totalCost ?? 0)}
                      </span>
                    }
                  />
                  <ul className="flex flex-col text-sm">
                    {c.costs.map((x) => (
                      <li
                        key={x.id}
                        className="border-rule flex justify-between gap-4 border-b py-2 first:pt-0 last:border-0"
                      >
                        <span>
                          {x.name}
                          {x.description && <span className="text-muted"> · {x.description}</span>}
                          {(x.receiptCode || x.receiptUrl) && (
                            <span className="text-muted block text-xs">
                              Receipt {x.receiptCode}
                              {x.receiptUrl && (
                                <>
                                  {' '}
                                  <a
                                    href={x.receiptUrl}
                                    target="_blank"
                                    rel="noreferrer"
                                    className="underline underline-offset-2"
                                  >
                                    photo
                                  </a>
                                </>
                              )}
                            </span>
                          )}
                        </span>
                        <span className="flex flex-none items-center gap-1 tabular-nums">
                          {formatVnd(x.amount)}
                          {c.allowedActions.includes('edit_own_cost') &&
                            x.addedById === user?.id && (
                              <IconAction
                                icon="compose"
                                label={`Edit ${x.name}`}
                                onClick={() => setEditingCost(x)}
                              />
                            )}
                        </span>
                      </li>
                    ))}
                  </ul>
                  {editingCost && (
                    <AddCostDialog
                      caseId={c.id}
                      cost={editingCost}
                      open
                      onClose={() => setEditingCost(null)}
                    />
                  )}
                </Card>
              )}

              {c.incidentReport && <IncidentReportCard report={c.incidentReport} />}

              {c.rating && (
                <Card>
                  <CardHeader title="Customer rating" aside={formatDateTime(c.rating.ratedAt)} />
                  <div className="flex items-center gap-3">
                    <StarsView stars={c.rating.stars} />
                    <span className="text-muted text-sm tabular-nums">{c.rating.stars} / 5</span>
                  </div>
                  {c.rating.comment && <p className="mt-2 text-sm">“{c.rating.comment}”</p>}
                </Card>
              )}
            </>
          )}

          {historyTab ? (
            tab === 'history' && (
              <Card>
                <CardHeader
                  title="History"
                  aside={<TreePill icon="log" value={c.history.length} label="Changes" />}
                />
                <StatusTimeline history={c.history} />
              </Card>
            )
          ) : (
            <>
              {/* 16/11: the history is the case's own story, so it reads in the main column (the right rail
              keeps the deadline and the people); before, the main column ended early beside a long rail. */}
              <Card>
                <CardHeader
                  title="History"
                  aside={<TreePill icon="log" value={c.history.length} label="Changes" />}
                />
                {/* Meeting 07/11: a long history scrolls inside its card instead of stretching the page. */}
                <div
                  tabIndex={0}
                  aria-label="Status history"
                  className="rounded-control focus-visible:ring-accent/20 -mx-1 max-h-96 overflow-y-auto px-1 focus-visible:ring-2 focus-visible:outline-none"
                >
                  <StatusTimeline history={c.history} />
                </div>
              </Card>
            </>
          )}
        </div>

        <div className="flex flex-col gap-6">
          <EmergencyCard c={c} now={query.dataUpdatedAt} />
          {c.decisionInfo && <DecisionInfoCard info={c.decisionInfo} />}
          <SlaPanel c={c} />

          <Card>
            <CardHeader title="People" />
            {/* Council 21/12 (look E): an icon per line, the label is its tooltip. */}
            <div className="flex flex-col gap-3 text-sm">
              {c.isPreventive ? (
                <IconLine icon="calendar" label="Made by">
                  {c.planId && seesRejections ? (
                    <Link to={planDetailPath(c.planId)} className="underline underline-offset-2">
                      Maintenance plan
                    </Link>
                  ) : (
                    'Maintenance plan'
                  )}
                </IconLine>
              ) : (
                <IconLine icon="compose" label="Reported by">
                  {c.requester?.fullName ?? '—'}
                </IconLine>
              )}
              <IconLine icon="shield" label="Staff in charge">
                {c.staff?.fullName ?? '—'}
              </IconLine>
              <IconLine icon="wrench" label="Technician">
                {c.technician?.fullName ?? <span className="text-muted">Not assigned</span>}
              </IconLine>
              {seesWork && (c.workedHours !== null || c.clockStartedAt) && (
                <IconLine icon="clock" label="Work hours">
                  <span className="flex items-center gap-2 tabular-nums">
                    {workedHoursNow(c, query.dataUpdatedAt).toFixed(2)} h
                    {c.clockStartedAt && (
                      <span
                        role="img"
                        aria-label="Clock running"
                        title="Clock running"
                        className="bg-positive size-2 rounded-full"
                      />
                    )}
                  </span>
                </IconLine>
              )}
              <IconLine icon="bolt" label="Urgency">
                <UrgencyText urgency={c.urgency} />
              </IconLine>
              {(c.plannedStartAt || c.plannedEndAt) && (
                <IconLine icon="week" label="Planned">
                  <span className="tabular-nums">
                    {formatDateTime(c.plannedStartAt)}
                    {c.plannedEndAt && <> → {formatDateTime(c.plannedEndAt)}</>}
                  </span>
                </IconLine>
              )}
              {c.followers.length > 0 && (
                <IconLine icon="users" label="Also followed by">
                  {c.followers.map((f) => f.fullName).join(', ')}
                </IconLine>
              )}
            </div>
          </Card>

          {seesRejections && c.rejections.length > 0 && (
            <Card>
              <CardHeader
                title="Declined by"
                aside={<TreePill icon="close" value={c.rejections.length} label="Declines" />}
              />
              <RejectionList rejections={c.rejections} />
            </Card>
          )}
        </div>
      </div>
    </div>
  )
}

/** Loading: the final layout with grey bars at their real sizes. */
function DetailSkeleton({ above }: { above: ReactNode }) {
  return (
    <div className="flex flex-col gap-5" aria-busy="true" aria-label="Loading case">
      <div>
        {above && <div className="text-muted mb-1 text-sm">{above}</div>}
        <div className="bg-raised h-7 w-80 rounded" />
        <div className="bg-raised mt-2 h-4 w-56 rounded" />
      </div>
      <div className="border-border h-[78px] border-y" />
      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
        <div className="border-border rounded-card h-72 border" />
        <div className="border-border rounded-card h-48 border" />
      </div>
    </div>
  )
}
