import type { ReactNode } from 'react'
import { Badge, Card, CardHeader } from '@/shared/ui'
import { formatDate, formatDateTime } from '@/shared/utils/format'
import type { Assessment, DecisionInfo } from '../types'

/** F5 step ①: what the technician found and why they ask for an outside party. */
export function AssessmentCard({ assessment }: { assessment: Assessment }) {
  return (
    <Card>
      <CardHeader title="Outside party requested" aside={formatDateTime(assessment.assessedAt)} />
      <dl className="grid gap-4 text-sm sm:grid-cols-2">
        <Item label="What is wrong">{assessment.condition}</Item>
        <Item label="Why">{assessment.cause}</Item>
      </dl>
    </Card>
  )
}

/**
 * F5 step ③ decision board: facts, no money (G4, G5, N22). "Consider replacing" is a hint; the staff decide.
 * The age counts from when the asset was registered (the ERD has no install date).
 */
export function DecisionInfoCard({ info }: { info: DecisionInfo }) {
  return (
    <Card>
      <CardHeader
        title="For the decision"
        aside={info.suggestReplace ? <Badge tone="warning">Consider replacing</Badge> : undefined}
      />
      <dl className="flex flex-col gap-3 text-sm">
        <Row label="Repairs in 12 months">
          <span className="tabular-nums">{info.repairsLast12Months}</span>
        </Row>
        <Row label="Reopened in 12 months">
          <span className="tabular-nums">{info.reopensLast12Months}</span>
        </Row>
        <Row label="Age">
          <span className="tabular-nums">{info.assetAgeYears} years</span>
        </Row>
        <Row label="Warranty">
          {info.warrantyEndDate
            ? `${info.underWarranty ? 'until' : 'ended'} ${formatDate(info.warrantyEndDate)}`
            : '—'}
        </Row>
        {info.manufacturerName && (
          <Row label="Manufacturer">
            {info.manufacturerName}
            {info.manufacturerPhone && (
              <div className="text-muted text-xs">{info.manufacturerPhone}</div>
            )}
          </Row>
        )}
      </dl>
      {info.reasons.length > 0 && (
        <ul className="border-rule mt-4 flex list-disc flex-col gap-1 border-t pt-3 pl-4 text-[13px]">
          {info.reasons.map((r) => (
            <li key={r}>{r}</li>
          ))}
        </ul>
      )}
    </Card>
  )
}

function Item({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <dt className="text-muted mb-0.5 text-xs">{label}</dt>
      <dd className="whitespace-pre-line">{children}</dd>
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
