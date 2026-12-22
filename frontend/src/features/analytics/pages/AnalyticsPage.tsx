import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { caseDetailPath, paths } from '@/app/paths'
import { useAuth } from '@/features/auth'
import {
  Alert,
  Button,
  Card,
  EmptyBlock,
  ErrorBlock,
  FilterDate,
  FilterSelect,
  Icon,
  LoadingBlock,
  PageHeader,
  PanelHeader,
  Rise,
  Segmented,
  SortHeader,
  sortRows,
  Tabs,
  Dialog,
  DialogActions,
  type SortState,
} from '@/shared/ui'
import { errorText } from '@/lib/api-error'
import { formatDateTime, formatVnd } from '@/shared/utils/format'
import { AttentionList } from '../components/AttentionList'
import { BarList } from '../components/Bars'
import { ColumnChart } from '../components/ColumnChart'
import { KpiGrid } from '../components/KpiGrid'
import { KpiPill } from '../components/KpiPill'
import { ProblemAssets } from '../components/ProblemAssets'
import { BuildingLeague, ThroughputArea } from '../components/TeamViz'
import { WorkMix } from '../components/WorkMix'
import { hours, minutes, percent } from '../format'
import { useChart, useExport, useFailures, useOverview, useTechnicianStats } from '../hooks'
import type {
  AnalyticsFilters,
  Chart,
  ChartMetric,
  ChartStep,
  ExportTab,
  Overview,
  TechnicianRow,
} from '../types'

type Tab = 'overview' | 'charts' | 'technicians' | 'failures' | 'attention'

const EXPORT_TAB: Record<Tab, ExportTab> = {
  overview: 'Overview',
  charts: 'Charts',
  technicians: 'Technicians',
  failures: 'Failures',
  attention: 'Attention',
}

/** yyyy-MM-dd of a local date. */
function isoDay(d: Date) {
  return new Date(d.getTime() - d.getTimezoneOffset() * 60_000).toISOString().slice(0, 10)
}

/** From the same day `months` months (or `days` days) ago to today. Called from event handlers and state setup only. */
function rangeBack(months: number, days = 0) {
  const from = new Date()
  from.setMonth(from.getMonth() - months)
  from.setDate(from.getDate() - days)
  return { from: isoDay(from), to: isoDay(new Date()) }
}

/**
 * ANA-01..04 (F6, managers of their buildings; read only, BR-12). Meeting note 18/11: the period is From – To (by
 * default a month back to today) and every figure is a total or an average over it, with no comparison; a Charts tab;
 * Export saves the tab on screen as an Excel file. The choices live in the URL so a link shows the same numbers.
 */
export function AnalyticsPage() {
  const { user } = useAuth()
  const isManager = user?.role === 'manager'
  const [params, setParams] = useSearchParams()
  const [defaults] = useState(() => rangeBack(1))
  const filters: AnalyticsFilters = {
    from: params.get('from') || defaults.from,
    to: params.get('to') || defaults.to,
    buildingId: params.get('building') ? Number(params.get('building')) : undefined,
  }
  // Council 21/12: high level first, then one level down (people, assets, the action list), the trends last.
  const tabs: { value: Tab; label: string }[] = [
    { value: 'overview', label: 'Overview' },
    // Technicians and Assets read manager-only endpoints.
    ...(isManager
      ? [
          { value: 'technicians' as const, label: 'Technicians' },
          { value: 'failures' as const, label: 'Assets' },
        ]
      : []),
    { value: 'attention', label: 'Needs attention' },
    ...(isManager ? [{ value: 'charts' as const, label: 'Trends' }] : []),
  ]
  const tab = tabs.find((t) => t.value === params.get('tab'))?.value ?? 'overview'
  const set = (patch: Record<string, string>) => {
    const next = new URLSearchParams(params)
    for (const [key, value] of Object.entries(patch)) {
      if (value) next.set(key, value)
      else next.delete(key)
    }
    setParams(next, { replace: true })
  }
  // The building list comes from the overview of all the caller's buildings.
  const scope = useOverview({ from: filters.from, to: filters.to })
  const buildings = scope.data?.byBuilding ?? []
  const exportFile = useExport()
  const chartChoice = chartChoiceOf(params)
  const technicianSort = technicianSortOf(params)
  // The Charts tab's window: the button last pressed; a typed From or To reads as no window.
  const windowValue = params.get('window') ?? (params.get('from') || params.get('to') ? '' : '1m')

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Analytics"
        actions={
          <>
            <div className="flex flex-wrap items-center gap-2">
              {/* "Needs attention" is about now: no period */}
              {tab !== 'attention' && (
                <>
                  <FilterDate
                    label="From"
                    value={filters.from!}
                    max={filters.to}
                    onChange={(v) => set({ from: v, window: '' })}
                  />
                  <FilterDate
                    label="To"
                    value={filters.to!}
                    min={filters.from}
                    onChange={(v) => set({ to: v, window: '' })}
                  />
                </>
              )}
              {buildings.length > 1 && (
                <FilterSelect
                  label="Building"
                  value={filters.buildingId ? String(filters.buildingId) : ''}
                  onChange={(e) => set({ building: e.target.value })}
                >
                  <option value="">All</option>
                  {buildings.map((b) => (
                    <option key={b.buildingId} value={b.buildingId}>
                      {b.name}
                    </option>
                  ))}
                </FilterSelect>
              )}
            </div>
            <Button
              variant="secondary"
              loading={exportFile.isPending}
              onClick={() =>
                exportFile.mutate({
                  ...filters,
                  tab: EXPORT_TAB[tab],
                  metric: chartChoice.metric,
                  step: chartChoice.step,
                  sort: technicianSort?.key,
                  descending: technicianSort?.dir === 'desc',
                })
              }
            >
              Export
            </Button>
          </>
        }
      />
      {exportFile.error && <Alert>{errorText(exportFile.error)}</Alert>}
      <Tabs items={tabs} value={tab} onChange={(v) => set({ tab: v })} />
      {tab === 'overview' && <OverviewTab filters={filters} isManager={isManager} />}
      {tab === 'charts' && isManager && (
        <ChartsTab filters={filters} choice={chartChoice} windowValue={windowValue} set={set} />
      )}
      {tab === 'technicians' && isManager && (
        <TechniciansTab filters={filters} sort={technicianSort} set={set} />
      )}
      {tab === 'failures' && isManager && <FailuresTab filters={filters} />}
      {tab === 'attention' && <AttentionList buildingId={filters.buildingId} />}
    </div>
  )
}

// ----- ANA-01 -----

function OverviewTab({ filters, isManager }: { filters: AnalyticsFilters; isManager: boolean }) {
  const q = useOverview(filters)
  const failures = useFailures(filters, isManager)
  if (q.isPending) return <LoadingBlock rows={6} />
  if (q.error)
    return (
      <ErrorBlock
        what="the numbers"
        message={errorText(q.error)}
        onRetry={() => void q.refetch()}
      />
    )
  // While a new period loads, the old numbers stay, dimmed.
  return (
    <div className={q.isPlaceholderData ? 'opacity-60 transition-opacity' : 'transition-opacity'}>
      <OverviewView o={q.data} isManager={isManager} failures={failures} />
    </div>
  )
}

/**
 * Council 21/12, comment 8: the same tiles as the Manager home (formulas in their tooltips), came in vs finished per
 * week, planned vs reactive work, the buildings by SLA met and the assets that fail most. Duplicates are not counted.
 */
function OverviewView({
  o,
  isManager,
  failures,
}: {
  o: Overview
  isManager: boolean
  failures: ReturnType<typeof useFailures>
}) {
  return (
    <div className="flex flex-col gap-5">
      <KpiGrid o={o} isManager={isManager} />
      <div className="grid items-stretch gap-5 xl:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
        <Rise index={8}>
          <Card className="h-full">
            <PanelHeader title="Came in vs finished" />
            <ThroughputArea weekly={o.weekly} />
          </Card>
        </Rise>
        <Rise index={9}>
          <Card className="h-full">
            <PanelHeader title="Work mix" />
            <WorkMix mix={o.mix} plannedRate={o.plannedRate} />
          </Card>
        </Rise>
      </div>
      <div className={isManager ? 'grid items-start gap-5 lg:grid-cols-2' : 'grid gap-5'}>
        <Card>
          <PanelHeader title="Buildings" />
          <div className="-mr-2 max-h-[360px] overflow-y-auto pr-2">
            <BuildingLeague buildings={o.byBuilding} />
          </div>
        </Card>
        {isManager && (
          <Card>
            <PanelHeader title="Problem assets" />
            {failures.data ? (
              <ProblemAssets
                assets={failures.data.problemAssets}
                limit={5}
                moreTo={`${paths.analytics}?tab=failures`}
              />
            ) : failures.error ? (
              <ErrorBlock
                what="the assets"
                message={errorText(failures.error)}
                onRetry={() => void failures.refetch()}
              />
            ) : (
              <LoadingBlock rows={3} />
            )}
          </Card>
        )}
      </div>
    </div>
  )
}

// ----- Charts (meeting note 18/11) -----

/**
 * Council 21/12: the trends a manager needs and the screens above do not already show (8 of the 11 old metrics
 * repeated the tiles, the week chart or the technician table): SLA met, the backlog, and the costs three ways.
 */
const METRICS: readonly (readonly [ChartMetric, string])[] = [
  ['SlaMet', 'SLA met'],
  ['Backlog', 'Backlog'],
  ['CostByKind', 'Cost by kind'],
  ['CostTotal', 'Cost by building'],
  ['CostByFault', 'Cost by fault'],
]

const STEPS: { value: ChartStep; label: string }[] = [
  { value: 'Day', label: 'Day' },
  { value: 'Week', label: 'Week' },
  { value: 'Month', label: 'Month' },
]

interface ChartChoice {
  metric: ChartMetric
  step: ChartStep
}

function chartChoiceOf(params: URLSearchParams): ChartChoice {
  const metric = METRICS.find(([m]) => m === params.get('metric'))?.[0] ?? METRICS[0]![0]
  const step = STEPS.find((s) => s.value === params.get('step'))?.value ?? 'Week'
  return { metric, step }
}

/** How one value of the chart reads, by its unit. */
function valueText(unit: Chart['unit'], value: number | null) {
  if (value === null) return '—'
  switch (unit) {
    case '%':
      return `${Math.round(value)}%`
    case 'hours':
      return hours(value)
    case 'minutes':
      return minutes(value)
    case 'VND':
      return formatVnd(value)
    default:
      return String(Math.round(value * 10) / 10)
  }
}

function ChartsTab({
  filters,
  choice,
  windowValue,
  set,
}: {
  filters: AnalyticsFilters
  choice: ChartChoice
  windowValue: string
  set: (patch: Record<string, string>) => void
}) {
  const q = useChart({ ...filters, metric: choice.metric, step: choice.step })
  const metricLabel = METRICS.find(([m]) => m === choice.metric)?.[1] ?? ''
  // The window buttons set From – To.
  const windows = [
    { value: '1w', label: '1 week', range: () => rangeBack(0, 7) },
    { value: '1m', label: '1 month', range: () => rangeBack(1) },
    { value: '3m', label: '3 months', range: () => rangeBack(3) },
  ]

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center gap-2">
        <FilterSelect
          label="Show"
          neutral
          value={choice.metric}
          onChange={(e) => set({ metric: e.target.value })}
        >
          {METRICS.map(([m, label]) => (
            <option key={m} value={m}>
              {label}
            </option>
          ))}
        </FilterSelect>
        <Segmented
          label="Window"
          value={windowValue}
          onChange={(v) => {
            const w = windows.find((x) => x.value === v)
            if (w) set({ ...w.range(), window: v })
          }}
          options={windows.map((w) => ({ value: w.value, label: w.label }))}
        />
        <FilterSelect
          label="Each"
          neutral
          value={choice.step}
          onChange={(e) => set({ step: e.target.value })}
        >
          {STEPS.map((s) => (
            <option key={s.value} value={s.value}>
              {s.label}
            </option>
          ))}
        </FilterSelect>
      </div>
      {q.isPending ? (
        <LoadingBlock rows={6} />
      ) : q.error ? (
        <ErrorBlock
          what="the chart"
          message={errorText(q.error)}
          onRetry={() => void q.refetch()}
        />
      ) : (
        <div
          className={
            'grid gap-5 transition-opacity xl:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]' +
            (q.isPlaceholderData ? ' opacity-60' : '')
          }
        >
          <Card>
            <PanelHeader title={metricLabel} />
            <ColumnChart
              axis={(v) => valueText(q.data.unit, v)}
              columns={q.data.points.map((p) => {
                const day = new Date(p.start)
                const label =
                  choice.step === 'Month'
                    ? day.toLocaleDateString('en-GB', { month: 'short', year: '2-digit' })
                    : day.toLocaleDateString('en-GB', { day: 'numeric', month: 'short' })
                return {
                  key: p.start,
                  label,
                  title: choice.step === 'Week' ? `Week of ${label}` : label,
                  value: p.value,
                  valueText: valueText(q.data.unit, p.value),
                }
              })}
            />
          </Card>
          <Card>
            <PanelHeader title={`By ${q.data.breakdownBy.toLowerCase()}`} />
            {q.data.breakdown.length === 0 ? (
              <EmptyBlock>Nothing in this period.</EmptyBlock>
            ) : (
              <BarList
                unit={q.data.unit}
                rows={q.data.breakdown.map((b) => ({
                  key: b.name,
                  label: b.name,
                  value: b.value,
                  valueText: valueText(q.data.unit, b.value),
                }))}
              />
            )}
          </Card>
        </div>
      )}
    </div>
  )
}

// ----- ANA-02 -----

// Council 21/12: avg time (= labour / completed) and reopened (inside first-time fix) are gone.
type TechnicianKey =
  'name' | 'completed' | 'onTime' | 'firstTimeFix' | 'rating' | 'labour' | 'open' | 'declined'

const TECHNICIAN_VALUES: Record<TechnicianKey, (t: TechnicianRow) => string | number | null> = {
  name: (t) => t.technician.fullName,
  completed: (t) => t.completed,
  onTime: (t) => t.onTimeRate,
  firstTimeFix: (t) => t.firstTimeFixRate ?? null,
  rating: (t) => t.avgRating,
  labour: (t) => t.laborHours,
  open: (t) => t.openNow,
  declined: (t) => t.declines,
}

/** The technician table's sort lives in the URL, so Export saves the same order. */
function technicianSortOf(params: URLSearchParams): SortState<TechnicianKey> | null {
  const key = params.get('sort')
  if (!key || !(key in TECHNICIAN_VALUES)) return null
  return { key: key as TechnicianKey, dir: params.get('dir') === 'desc' ? 'desc' : 'asc' }
}

/** Leader 09/12: the declines of one technician in the period: when, which case, and why. */
function DeclinesDialog({ row, onClose }: { row: TechnicianRow | null; onClose: () => void }) {
  return (
    <Dialog
      open={row !== null}
      onClose={onClose}
      title={row ? `Declines · ${row.technician.fullName} (${row.declines})` : 'Declines'}
    >
      <ul className="divide-rule flex flex-col divide-y">
        {row?.declineList.map((d) => (
          <li key={`${d.caseId}-${d.at}`} className="py-3">
            <div className="flex flex-wrap items-baseline gap-x-3 text-sm">
              <span className="text-muted tabular-nums">{formatDateTime(d.at)}</span>
              <Link
                to={caseDetailPath(d.caseId)}
                className="tabular-nums underline underline-offset-2"
              >
                {d.caseCode}
              </Link>
              <span className="min-w-0 truncate">{d.caseTitle}</span>
            </div>
            <p className="mt-1 text-sm">“{d.reason}”</p>
          </li>
        ))}
      </ul>
      <DialogActions>
        <Button variant="ghost" onClick={onClose}>
          Close
        </Button>
      </DialogActions>
    </Dialog>
  )
}

function TechniciansTab({
  filters,
  sort,
  set,
}: {
  filters: AnalyticsFilters
  sort: SortState<TechnicianKey> | null
  set: (patch: Record<string, string>) => void
}) {
  const q = useTechnicianStats(filters, true)
  const [opened, setOpened] = useState<TechnicianRow | null>(null)
  const onSort = (key: TechnicianKey) =>
    set({ sort: key, dir: sort?.key === key && sort.dir === 'asc' ? 'desc' : 'asc' })
  if (q.isPending) return <LoadingBlock rows={5} />
  if (q.error)
    return (
      <ErrorBlock
        what="the technicians"
        message={errorText(q.error)}
        onRetry={() => void q.refetch()}
      />
    )
  if (q.data.length === 0) return <EmptyBlock>No technicians in this period.</EmptyBlock>
  const rows = sortRows(q.data, sort, TECHNICIAN_VALUES)
  const head = (key: TechnicianKey, label: string, align: 'left' | 'right' = 'right') => (
    <SortHeader sortKey={key} sort={sort} onSort={onSort} align={align} className="h-10">
      {label}
    </SortHeader>
  )
  return (
    <Card
      padding="none"
      className={'overflow-x-auto transition-opacity' + (q.isPlaceholderData ? ' opacity-60' : '')}
    >
      <table className="w-full min-w-[640px] text-left text-sm">
        <thead>
          <tr className="border-border text-muted border-b text-xs [&>th:first-child]:pl-4">
            {head('name', 'Technician', 'left')}
            {head('completed', 'Completed')}
            {head('onTime', 'SLA met')}
            {head('firstTimeFix', 'First-time fix')}
            {head('rating', 'Rating')}
            {head('labour', 'Labour')}
            {head('open', 'Open now')}
          </tr>
        </thead>
        <tbody className="tabular-nums">
          {rows.map((t) => (
            <tr key={t.technician.id} className="border-rule border-b last:border-0">
              <td className="px-4 py-3">
                <span className="flex items-center gap-2">
                  <span className="min-w-0 truncate">{t.technician.fullName}</span>
                  {t.fewCases && (
                    <span
                      role="img"
                      aria-label="Under 5 cases: the rates are not reliable yet"
                      title="Under 5 cases: the rates are not reliable yet"
                    >
                      <Icon name="info" className="text-muted size-4" />
                    </span>
                  )}
                  {/* Leader 09/12: the reasons open from the count; council 21/12: as a pill. */}
                  {t.declines > 0 && (
                    <button
                      type="button"
                      className="rounded-full"
                      aria-label={`Show the ${t.declines} declines of ${t.technician.fullName}`}
                      onClick={() => setOpened(t)}
                    >
                      <KpiPill
                        icon="swap"
                        value={t.declines}
                        tone={t.declines >= 3 ? 'warn' : 'neutral'}
                        label={`${t.declines} jobs declined`}
                      />
                    </button>
                  )}
                </span>
              </td>
              <td className="py-3 pr-4 text-right">{t.completed}</td>
              <td className="py-3 pr-4 text-right">{percent(t.onTimeRate)}</td>
              <td className="py-3 pr-4 text-right">{percent(t.firstTimeFixRate ?? null)}</td>
              <td className="py-3 pr-4 text-right">{t.avgRating?.toFixed(1) ?? '—'}</td>
              <td className="py-3 pr-4 text-right">{t.laborHours} h</td>
              <td className="py-3 pr-4 text-right">{t.openNow}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <DeclinesDialog row={opened} onClose={() => setOpened(null)} />
    </Card>
  )
}

// ----- ANA-03 -----

function FailuresTab({ filters }: { filters: AnalyticsFilters }) {
  const q = useFailures(filters)
  if (q.isPending) return <LoadingBlock rows={5} />
  if (q.error)
    return (
      <ErrorBlock what="the assets" message={errorText(q.error)} onRetry={() => void q.refetch()} />
    )
  const f = q.data
  return (
    <div
      className={
        'grid items-start gap-5 transition-opacity lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]' +
        (q.isPlaceholderData ? ' opacity-60' : '')
      }
    >
      <Card>
        <PanelHeader title="By fault" />
        {f.byServiceType.length === 0 ? (
          <EmptyBlock>No case in this period.</EmptyBlock>
        ) : (
          <BarList
            unit="cases"
            rows={f.byServiceType.map((s) => ({
              key: s.id,
              label: s.name,
              value: s.cases,
              detail: s.avgResolutionHours === null ? undefined : hours(s.avgResolutionHours),
            }))}
          />
        )}
      </Card>
      <Card>
        <PanelHeader title="Problem assets" />
        <ProblemAssets assets={f.problemAssets} />
      </Card>
    </div>
  )
}
