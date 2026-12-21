/** Mirrors backend Modules/Analytics/Dtos (F6). Rates are 0..1, durations in minutes or hours as named. */

export interface AnalyticsFilters {
  /** yyyy-MM-dd, local dates, both included. Empty = from a month ago to today. */
  from?: string
  to?: string
  buildingId?: number
}

export interface Period {
  from: string
  to: string
}

/**
 * KPIs of one period (incidents F3 / F4). Duplicates are not counted (N5).
 * onTimeRate: by the deadline in force.
 */
export interface KpiSet {
  reported: number
  rejected: number
  cancelled: number
  completed: number
  avgFirstResponseMinutes: number | null
  avgResolutionHours: number | null
  onTimeRate: number | null
  reopenRate: number | null
  /** Managers only. */
  avgRating: number | null
  /** How many ratings avgRating averages (managers only). */
  ratings: number
  technicianDeclines: number
  /** Council 21/12: done and never reopened (nor a "not fixed" report accepted or waiting), of the done. */
  firstTimeFixRate?: number | null
}

export interface Overview {
  period: Period
  current: KpiSet
  emergency: {
    count: number
    avgAcknowledgeMinutes: number | null
    avgFixHours: number | null
    downgraded: number
    merged: number
  }
  /** S03: done by the end of the due day. */
  preventive: {
    due: number
    onTime: number
    onTimeRate: number | null
    inspected: number
    passedRate: number | null
  }
  holdTime: { reason: string; times: number; totalHours: number; avgHours: number }[]
  weekly: { weekStart: string; reported: number; completed: number }[]
  byBuilding: {
    buildingId: number
    name: string
    reported: number
    completed: number
    onTimeRate: number | null
    openNow: number
    overdueNow: number
  }[]
  /** Council 21/12, counted now: open work, past its deadline, open incidents older than 7 days. */
  backlog: { open: number; late: number; aged: number }
  /** Work orders completed in the period by kind. */
  mix: { preventive: number; incident: number; emergency: number }
  /** Preventive share of mix (planned vs reactive). */
  plannedRate: number | null
  /** Managers only (null for the staff). */
  costTotal: number | null
  costPerWorkOrder: number | null
}

/** ANA-02. fewCases: under 5 completed, the rates are not reliable yet. */
export interface TechnicianRow {
  technician: { id: number; fullName: string }
  completed: number
  avgCompletionHours: number | null
  onTimeRate: number | null
  reopenRate: number | null
  avgRating: number | null
  laborHours: number
  openNow: number
  declines: number
  /** Leader 09/12: every decline of the period, newest first (opened from the count). */
  declineList: DeclineItem[]
  fewCases: boolean
  firstTimeFixRate?: number | null
}

export interface DeclineItem {
  at: string
  caseId: number
  caseCode: string
  caseTitle: string
  reason: string
}

export interface Failures {
  period: Period
  byServiceType: { id: number; name: string; cases: number; avgResolutionHours: number | null }[]
  byAssetType: { group: string; cases: number }[]
  problemAssets: {
    id: number
    name: string
    location: string
    typeName: string
    repairs: number
    repairsLast30Days: number
    underWarranty: boolean
    /** Mean days between failures (2 reports or more). */
    mtbfDays?: number | null
  }[]
}

export type AttentionKind =
  | 'overdue_case'
  | 'long_hold'
  | 'preventive_overdue'
  | 'frequent_failure'
  | 'extended_twice'
  | 'technician_declines'
  | 'no_technician'
  | 'not_fixed_report'
  | 'emergency_not_acknowledged'

/** F6 step ④: shown only, no extra notification. */
export interface AttentionItem {
  kind: AttentionKind
  text: string
  caseId: number | null
  caseCode: string | null
  assetId: number | null
  planId: number | null
  technicianId: number | null
  since: string | null
}

/** The Charts tab (meeting note 18/11). Sent as the server's enum names. */
export type ChartMetric =
  | 'CasesReported'
  | 'CasesCompleted'
  | 'CasesLate'
  | 'TechnicianCompleted'
  | 'TechnicianOnTime'
  | 'TechnicianLabourHours'
  | 'StaffDecisions'
  | 'StaffFirstResponse'
  | 'CostTotal'
  | 'CostByFault'
  | 'CostByKind'
  | 'SlaMet'
  | 'Backlog'

export type ChartStep = 'Day' | 'Week' | 'Month'

export interface ChartQuery extends AnalyticsFilters {
  metric: ChartMetric
  step: ChartStep
}

export interface Chart {
  period: Period
  unit: 'cases' | '%' | 'hours' | 'minutes' | 'VND'
  points: { start: string; value: number | null }[]
  breakdownBy: string
  breakdown: { name: string; value: number }[]
}

export type ExportTab = 'Overview' | 'Charts' | 'Technicians' | 'Failures' | 'Attention'

/** The page as it is on screen (meeting note 18/11: the file holds what the page shows). */
export interface ExportQuery extends AnalyticsFilters {
  tab: ExportTab
  metric?: ChartMetric
  step?: ChartStep
  sort?: string
  descending?: boolean
}
