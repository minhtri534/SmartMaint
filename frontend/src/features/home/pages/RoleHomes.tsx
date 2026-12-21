import { useState } from 'react'
import { Link } from 'react-router'
import { paths } from '@/app/paths'
import {
  AttentionList,
  BuildingLeague,
  KpiGrid,
  KpiPill,
  ProblemAssets,
  ThroughputArea,
  useFailures,
  useOverview,
  WorkMix,
} from '@/features/analytics'
import { FINAL_STATUSES, isOverdue, useCases, type CaseSummary } from '@/features/cases'
import { useFacilityTree } from '@/features/facilities'
import {
  Card,
  ErrorBlock,
  Icon,
  KpiCard,
  LinkButton,
  LoadingBlock,
  PageHeader,
  PanelHeader,
  Rise,
  Segmented,
} from '@/shared/ui'
import { formatDateTime, formatRelative } from '@/shared/utils/format'
import { BuildingFloors } from '../components/BuildingFloors'
import { BreakdownDonut, RequestTracker } from '../components/CustomerViz'
import { CaseList, HomePill } from '../components/HomeList'
import { CasePipeline, UrgencyMix } from '../components/StaffViz'
import { DeadlineRings, WeekPlanner } from '../components/TechnicianViz'

/*
 * Home pages per role (Screen catalog rule 15, F6), ui/mercato-style. 17/11, Leader: one home per role, each
 * built around the question that role asks every day:
 *   Customer   — "where is my request?"            → a parcel-style tracker per open request, what breaks most
 *   Technician — "what do I do this week?"         → a 7-day planner and the deadlines running out
 *   Staff      — "where is the work stuck?"        → the case pipeline by stage, the urgency mix, the floor map
 *   Manager    — "is the team keeping up?"         → KPI tiles, came in vs finished, work mix, buildings, problem assets
 * Every number links to the list behind it. Council 21/12 (comment 9, look E): few words, the counts are icon + number
 * tiles and pills, no sentence under the title, long lists end with "+N more".
 */

const DAY = 86_400_000
const isOpen = (c: CaseSummary) => !FINAL_STATUSES.includes(c.status)

function useHomeCases() {
  const cases = useCases(60_000)
  return { cases, data: cases.data ?? [] }
}

/** yyyy-MM-dd in local time, `offsetDays` from today (read once, when the page opens). */
const localDate = (offsetDays: number) => {
  const d = new Date(Date.now() + offsetDays * DAY)
  return new Date(d.getTime() - d.getTimezoneOffset() * 60_000).toISOString().slice(0, 10)
}

function CasesState({ cases }: { cases: ReturnType<typeof useCases> }) {
  if (cases.isPending) return <LoadingBlock rows={4} />
  if (cases.error)
    return (
      <ErrorBlock
        what="your cases"
        message={cases.error.message}
        onRetry={() => void cases.refetch()}
      />
    )
  return null
}

/** A card's "all" link as a round arrow (no words). */
function AllLink({ to, label }: { to: string; label: string }) {
  return (
    <Link
      to={to}
      aria-label={label}
      title={label}
      className="bump text-muted hover:text-ink grid size-8 flex-none place-items-center rounded-full transition-colors duration-150"
    >
      <Icon name="arrowRight" className="size-4" />
    </Link>
  )
}

// ----- EMP-01 -----

/** Customer: "Where is my request?" */
export function CustomerHome() {
  const { cases, data } = useHomeCases()
  const open = data.filter(isOpen)
  const done = data.filter((c) => c.status === 'completed')
  const notFixed = open.filter((c) => c.status !== 'completed')
  const now = cases.dataUpdatedAt
  // Fixed = reported done by the technician (completed or already closed), counted by when it was fixed.
  const fixed30 = data.filter(
    (c) =>
      (c.status === 'completed' || c.status === 'closed') &&
      c.completedAt !== null &&
      Date.parse(c.completedAt) >= now - 30 * DAY,
  )
  const finished = data
    .filter((c) => c.status === 'closed')
    .sort((a, b) => (b.completedAt ?? '').localeCompare(a.completedAt ?? ''))

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Overview"
        actions={
          <LinkButton variant="primary" to={paths.newRequest}>
            <Icon name="plus" className="size-4" />
            New request
          </LinkButton>
        }
      />
      <CasesState cases={cases} />
      {cases.data && (
        <>
          <div className="grid grid-cols-2 gap-3 sm:gap-5 xl:grid-cols-4">
            <KpiCard
              index={0}
              label="Open"
              value={notFixed.length}
              icon="requests"
              hue="orange"
              to={`${paths.myRequests}?tab=open`}
            />
            <KpiCard
              index={1}
              label="Being checked"
              value={done.length}
              icon="checklist"
              hue="green"
              to={`${paths.myRequests}?tab=open`}
            />
            <KpiCard
              index={2}
              label="Fixed · 30 d"
              value={fixed30.length}
              icon="checkCircle"
              hue="blue"
              to={`${paths.myRequests}?tab=finished`}
            />
            <KpiCard
              index={3}
              label="All"
              value={data.length}
              icon="list"
              hue="violet"
              to={paths.myRequests}
            />
          </div>
          <div className="grid items-start gap-5 xl:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
            <Rise index={4}>
              <Card>
                <PanelHeader
                  title="In progress"
                  aside={<AllLink to={`${paths.myRequests}?tab=open`} label="All open requests" />}
                />
                <RequestTracker cases={open} moreTo={`${paths.myRequests}?tab=open`} />
              </Card>
            </Rise>
            <Rise index={5}>
              <Card>
                <PanelHeader title="By kind" />
                <BreakdownDonut cases={data} />
              </Card>
            </Rise>
          </div>
          <Rise index={6}>
            <Card>
              <PanelHeader
                title="Recently closed"
                aside={
                  <AllLink to={`${paths.myRequests}?tab=finished`} label="All closed requests" />
                }
              />
              <CaseList
                rows={finished}
                moreTo={`${paths.myRequests}?tab=finished`}
                pills={(c) => (
                  <>
                    <HomePill icon="pin" value={c.location.roomName} label="Room" />
                    {c.completedAt && (
                      <HomePill
                        icon="checkCircle"
                        value={formatRelative(c.completedAt)}
                        label="Fixed"
                      />
                    )}
                  </>
                )}
                empty="Nothing closed yet."
              />
            </Card>
          </Rise>
        </>
      )}
    </div>
  )
}

// ----- TEC-01 -----

/** Technician: "What do I do this week?" — the planner, the deadlines running out, then the list. */
export function TechnicianHome() {
  const { cases, data } = useHomeCases()
  // Meeting 07/11: a job given to the technician waits as "approved" until they accept it.
  const newJobs = data.filter((c) => c.status === 'approved' || c.status === 'reopened')
  const working = data.filter((c) => c.status === 'accepted' || c.status === 'in_progress')
  const onHold = data.filter((c) => c.status === 'on_hold')
  const waitingCheck = data.filter((c) => c.status === 'completed')
  const byDeadline = [...newJobs, ...working, ...onHold].sort((a, b) =>
    (a.dueAt ?? '9999').localeCompare(b.dueAt ?? '9999'),
  )

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Today"
        actions={
          <LinkButton to={paths.workOrders}>
            <Icon name="wrench" className="size-4" />
            Work orders
          </LinkButton>
        }
      />
      <CasesState cases={cases} />
      {cases.data && (
        <>
          <div className="grid grid-cols-2 gap-3 sm:gap-5 xl:grid-cols-4">
            <KpiCard
              index={0}
              label="New"
              value={newJobs.length}
              icon="bell"
              hue="orange"
              to={paths.workOrders}
            />
            <KpiCard
              index={1}
              label="Working on"
              value={working.length}
              icon="wrench"
              hue="violet"
              to={paths.workOrders}
            />
            <KpiCard
              index={2}
              label="On hold"
              value={onHold.length}
              icon="clock"
              hue="blue"
              to={paths.workOrders}
            />
            <KpiCard
              index={3}
              label="To be checked"
              value={waitingCheck.length}
              icon="checklist"
              hue="green"
              to={`${paths.workOrders}?tab=done`}
            />
          </div>
          <div className="grid grid-cols-[minmax(0,1fr)] items-start gap-5 xl:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
            <Rise index={4}>
              <Card>
                <PanelHeader
                  title="Next 7 days"
                  aside={<AllLink to={paths.calendar} label="Calendar" />}
                />
                <WeekPlanner cases={data} now={cases.dataUpdatedAt} moreTo={paths.workOrders} />
              </Card>
            </Rise>
            <Rise index={5}>
              <Card>
                <PanelHeader title="Deadlines" />
                <DeadlineRings cases={data} />
              </Card>
            </Rise>
          </div>
          <Rise index={6}>
            <Card>
              <PanelHeader
                title="By deadline"
                aside={<AllLink to={paths.workOrders} label="All work orders" />}
              />
              <CaseList
                rows={byDeadline}
                limit={6}
                moreTo={paths.workOrders}
                // Meeting 07/11 and note 18/11: every job shows when it starts, then where its deadline stands.
                pills={(c) => (
                  <>
                    {c.plannedStartAt && (
                      <HomePill
                        icon="calendar"
                        value={formatDateTime(c.plannedStartAt)}
                        label="Starts"
                      />
                    )}
                    {isOverdue(c) ? (
                      <HomePill icon="clock" value="Late" label="Past the deadline" tone="alert" />
                    ) : c.dueAt ? (
                      <HomePill icon="clock" value={formatDateTime(c.dueAt)} label="Due" />
                    ) : c.expectedDueAt ? (
                      <HomePill
                        icon="clock"
                        value={formatDateTime(c.expectedDueAt)}
                        label="Expected due"
                      />
                    ) : c.isEmergencyFlow ? (
                      <HomePill icon="siren" value="Now" label="Emergency" tone="alert" />
                    ) : null}
                  </>
                )}
                empty="Nothing to do right now."
              />
            </Card>
          </Rise>
        </>
      )}
    </div>
  )
}

// ----- OFF-01 -----

/** Staff: "Where is the work stuck in my buildings?" */
export function StaffHome() {
  const { cases, data } = useHomeCases()
  const tree = useFacilityTree()
  // The title is the building itself when the staff member looks after one.
  const title = (tree.data?.length === 1 && tree.data[0]?.name) || 'Your buildings'

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title={title}
        actions={
          <LinkButton to={paths.cases}>
            <Icon name="queue" className="size-4" />
            Cases
          </LinkButton>
        }
      />
      <CasesState cases={cases} />
      {cases.data && (
        <>
          {/* Meeting note 18/11: what needs the staff member comes first. */}
          <Rise index={0}>
            <AttentionList limit={6} />
          </Rise>
          <Rise index={1}>
            <CasePipeline cases={data} />
          </Rise>
          <div className="grid items-start gap-5 lg:grid-cols-[minmax(0,7fr)_minmax(0,5fr)]">
            <Rise index={3}>
              <BuildingFloors cases={data} />
            </Rise>
            <Rise index={4}>
              <Card>
                <PanelHeader title="Urgency" />
                <UrgencyMix cases={data} now={cases.dataUpdatedAt} />
              </Card>
            </Rise>
          </div>
        </>
      )}
    </div>
  )
}

// ----- MGR-01 -----

/** Manager: "Is the team keeping up, and where not?" Read only (BR-12). */
type HomePeriod = '7' | '30' | '90'

const HOME_PERIODS: { value: HomePeriod; label: string }[] = [
  { value: '7', label: '7 d' },
  { value: '30', label: '30 d' },
  { value: '90', label: '90 d' },
]

/**
 * Council 21/12, comment 8: the KPIs a maintenance manager reads (SMRP / FM practice), one period chip for all of them
 * (open and late are counted now), few words: tiles, came in vs finished, the work mix, the buildings, the assets that
 * fail most, what needs attention.
 */
export function ManagerHome() {
  // The ranges are fixed when the page opens (no clock reads while rendering).
  const [ranges] = useState(() => ({
    '7': { from: localDate(-6), to: localDate(0) },
    '30': { from: localDate(-29), to: localDate(0) },
    '90': { from: localDate(-89), to: localDate(0) },
    // The weekly points start on a Monday: begin 11 Mondays before this week's, so the chart holds exactly 12 weeks.
    weeks: { from: localDate(-(((new Date().getDay() + 6) % 7) + 77)), to: localDate(0) },
  }))
  const [period, setPeriod] = useState<HomePeriod>('30')
  const overview = useOverview(ranges[period])
  const weeks = useOverview(ranges.weeks)
  const failures = useFailures(ranges[period])
  const o = overview.data

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Overview"
        actions={
          <>
            <Segmented label="Period" value={period} onChange={setPeriod} options={HOME_PERIODS} />
            <LinkButton to={paths.analytics}>
              <Icon name="chart" className="size-4" />
              Analytics
            </LinkButton>
          </>
        }
      />
      {overview.isPending ? (
        <LoadingBlock rows={2} />
      ) : overview.error ? (
        <ErrorBlock
          what="the numbers"
          message={overview.error.message}
          onRetry={() => void overview.refetch()}
        />
      ) : (
        <div
          className={
            overview.isPlaceholderData ? 'opacity-60 transition-opacity' : 'transition-opacity'
          }
        >
          <KpiGrid o={overview.data} isManager />
        </div>
      )}
      <div className="grid items-stretch gap-5 xl:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
        <Rise index={8}>
          <Card className="h-full">
            <PanelHeader
              title="Came in vs finished"
              aside={<KpiPill icon="calendar" value="12 w" label="Last 12 weeks" />}
            />
            {weeks.data ? <ThroughputArea weekly={weeks.data.weekly} /> : <LoadingBlock rows={4} />}
          </Card>
        </Rise>
        <Rise index={9}>
          <Card className="h-full">
            <PanelHeader title="Work mix" />
            {o ? <WorkMix mix={o.mix} plannedRate={o.plannedRate} /> : <LoadingBlock rows={3} />}
          </Card>
        </Rise>
      </div>
      <div className="grid items-start gap-5 lg:grid-cols-2">
        <Rise index={10}>
          <Card>
            <PanelHeader title="Buildings" />
            {o ? (
              <div className="-mr-2 max-h-[360px] overflow-y-auto pr-2">
                <BuildingLeague buildings={o.byBuilding} />
              </div>
            ) : (
              <LoadingBlock rows={3} />
            )}
          </Card>
        </Rise>
        <Rise index={11}>
          <Card>
            <PanelHeader title="Problem assets" />
            {failures.data ? (
              <ProblemAssets assets={failures.data.problemAssets} limit={5} />
            ) : failures.error ? (
              <ErrorBlock
                what="the assets"
                message={failures.error.message}
                onRetry={() => void failures.refetch()}
              />
            ) : (
              <LoadingBlock rows={3} />
            )}
          </Card>
        </Rise>
      </div>
      <Rise index={12}>
        <AttentionList limit={5} viewAll />
      </Rise>
    </div>
  )
}
