import type { ComponentProps, ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import {
  assetChangeDraftPath,
  caseDetailPath,
  facilityPath,
  paths,
  planDetailPath,
  qrLandingPath,
} from '@/app/paths'
import { useAuth } from '@/features/auth'
import { StatusBadge } from '@/features/cases'
import { TreeDot, TreePill, TreeTile } from '@/features/facilities'
import { AutoAddedMark } from '@/features/maintenance'
import {
  Badge,
  Card,
  CardHeader,
  EmptyBlock,
  ErrorBlock,
  Icon,
  type IconName,
  LinkButton,
  LoadingBlock,
  PageHeader,
} from '@/shared/ui'
import { formatAssetCode } from '@/shared/utils/asset-code'
import { formatDate, formatDateTime } from '@/shared/utils/format'
import { assetIcon } from '../asset-icon'
import { QrCode } from '../components/QrCode'
import { qrUrl } from '../qr-url'
import { useAsset } from '../hooks'
import type { AssetDetail, AssetPlan } from '../types'
import { AssetStatus } from '../components/AssetStatus'
import { ROOM_KIND_LABELS } from '@/features/asset-changes/types'

/**
 * AST-03 Asset detail: what it is, where, its warranty and its repair history (G5). Nobody edits it here (meeting note
 * 18/11): the staff of its building propose a change in a change list, a manager approves it.
 */
export function AssetDetailPage() {
  const { id } = useParams()
  const asset = useAsset(Number(id))
  if (asset.isPending) return <LoadingBlock rows={5} />
  if (asset.error)
    return (
      <ErrorBlock
        what="the asset"
        message={asset.error.message}
        onRetry={() => void asset.refetch()}
      />
    )
  return <AssetView a={asset.data} />
}

function AssetView({ a }: { a: AssetDetail }) {
  const { user } = useAuth()
  const can = (x: AssetDetail['allowedActions'][number]) => a.allowedActions.includes(x)
  // The staff have no asset list (meeting 07/11): their way back is the room's floor on the Buildings page.
  const isStaff = user?.role === 'staff'

  return (
    <div className="flex max-w-[960px] flex-col gap-5">
      <PageHeader
        above={
          isStaff ? (
            <LinkButton
              variant="ghost"
              to={facilityPath(a.location.buildingId, a.location.floorId)}
              className="-ml-3"
            >
              {a.location.buildingName}
            </LinkButton>
          ) : (
            <LinkButton variant="ghost" to={paths.assets} className="-ml-3">
              Assets
            </LinkButton>
          )
        }
        title={a.name}
        description={
          <span className="flex flex-wrap items-center gap-1.5">
            <span className="text-ink font-mono text-xs">{formatAssetCode(a.id)}</span>
            <TreePill icon="wrench" value={a.caseCount} label="Cases so far" />
            {a.openCases > 0 && (
              <span className="flex items-center gap-1" title={`${a.openCases} open`}>
                <TreeDot tone="alert" label="Open cases" />
                <span className="text-negative text-xs font-semibold tabular-nums">
                  {a.openCases}
                </span>
              </span>
            )}
            {a.frequentFailure && (
              <TreePill icon="trendUp" value={a.repairsLast12Months} label="Repairs in 12 months" />
            )}
            {a.warrantyEndDate && (
              <TreePill
                icon="shieldCheck"
                value={a.underWarranty ? formatDate(a.warrantyEndDate) : 'Ended'}
                label={a.underWarranty ? 'Under warranty until' : 'Warranty ended'}
              />
            )}
            {a.retiredAt && <Badge>Retired {formatDate(a.retiredAt)}</Badge>}
          </span>
        }
        actions={
          can('propose_change') && (
            <LinkButton
              variant="primary"
              to={assetChangeDraftPath({
                buildingId: a.location.buildingId,
                roomId: a.location.roomId,
              })}
            >
              <Icon name="compose" /> Propose a change
            </LinkButton>
          )
        }
      />

      <div className="grid gap-5 md:grid-cols-[minmax(0,1fr)_220px]">
        <Card>
          <div className="mb-4 flex items-center gap-3">
            <TreeTile icon={assetIcon(`${a.categoryName} ${a.typeName}`)} />
            <h2 className="text-section min-w-0 flex-1 truncate font-semibold">{a.typeName}</h2>
            <AssetStatus a={a} />
          </div>
          <dl className="flex flex-col gap-3 text-sm">
            <Row icon="pin" label="Place">
              {a.location.buildingName} · {a.location.floorName} · {a.location.roomName}
              <span className="text-muted"> ({ROOM_KIND_LABELS[a.location.roomKind]})</span>
            </Row>
            <Row icon="box" label="Category">
              {a.categoryName}
            </Row>
            <Row icon="truck" label="Manufacturer">
              {a.manufacturerName ?? <Dash />}
            </Row>
            <Row icon="wrench" label="Serviced by">
              {a.hasCopyright ? 'Manufacturer only' : 'Our team'}
            </Row>
            <Row icon="shield" label="Warranty">
              {a.warrantyEndDate ? formatDate(a.warrantyEndDate) : <Dash />}
            </Row>
            {a.quantity > 1 && (
              <Row icon="layers" label="Lot">
                ×{a.quantity}
              </Row>
            )}
            {a.info?.model && <Row label="Model">{a.info.model}</Row>}
            {a.info?.serialNumber && <Row label="Serial">{a.info.serialNumber}</Row>}
            {a.info?.yearMade && <Row label="Made">{a.info.yearMade}</Row>}
            {a.info?.installDate && <Row label="Installed">{formatDate(a.info.installDate)}</Row>}
            <Row icon="clock" label="Added">
              {formatDateTime(a.createdAt)}
            </Row>
          </dl>
          {a.info && a.info.specs.length > 0 && (
            <>
              <h3 className="text-muted mt-5 mb-2 text-xs font-semibold">Specs</h3>
              <dl className="flex flex-col gap-3 text-sm">
                {a.info.specs.map((s) => (
                  <Row key={s.name} label={s.name}>
                    {s.value}
                  </Row>
                ))}
              </dl>
            </>
          )}
          {a.info?.photoUrl && (
            <img
              src={a.info.photoUrl}
              alt={`Photo of ${a.name}`}
              className="border-rule mt-5 max-h-60 rounded-lg border object-cover"
            />
          )}
        </Card>
        <Card>
          <CardHeader title="QR label" />
          {a.retiredAt ? (
            <p className="text-muted text-sm">Retired: no label.</p>
          ) : (
            <div className="flex flex-col items-center gap-2">
              <QrCode text={qrUrl(qrLandingPath(a.id))} label={`QR code for ${a.name}`} />
              <LinkButton variant="ghost" to={`${paths.qrLabels}?assetId=${a.id}`}>
                <Icon name="qr" /> Print
              </LinkButton>
            </div>
          )}
        </Card>
      </div>

      {a.plans && a.tracking === 'item' && <PlansCard plans={a.plans} />}

      <Card>
        <CardHeader
          title="Repair history"
          aside={
            <span className="flex items-center gap-1.5">
              {a.frequentFailure && <Badge tone="warning">Fails often</Badge>}
              <TreePill icon="wrench" value={a.caseCount} label="Cases in total" />
            </span>
          }
        />
        {a.history === null ? (
          <p className="text-muted flex items-center gap-2 text-sm">
            <Icon name="shield" /> Hidden from the Administrator.
          </p>
        ) : a.history.length === 0 ? (
          <EmptyBlock>No case yet.</EmptyBlock>
        ) : (
          <ul className="flex flex-col">
            {a.history.map((c) => (
              <li
                key={c.id}
                className="border-rule flex items-start justify-between gap-3 border-b py-2.5 first:pt-0 last:border-0"
              >
                <div className="min-w-0 text-sm">
                  {c.title === null ? (
                    <span className="text-muted">Case in another building</span>
                  ) : (
                    <Link
                      to={caseDetailPath(c.id)}
                      className="font-medium underline-offset-2 hover:underline"
                    >
                      {c.title}
                    </Link>
                  )}
                  <div className="text-muted text-[13px]">
                    <span className="font-mono text-xs">{c.code}</span> ·{' '}
                    {formatDate(c.submittedAt)}
                  </div>
                </div>
                <StatusBadge status={c.status as ComponentProps<typeof StatusBadge>['status']} />
              </li>
            ))}
          </ul>
        )}
      </Card>
    </div>
  )
}

/** Council 21/12 (comment 6): the plans the asset is on, one compact icon row each. */
function PlansCard({ plans }: { plans: AssetPlan[] }) {
  return (
    <Card>
      <CardHeader
        title="Maintenance plans"
        aside={<TreePill icon="calendar" value={plans.length} label="Plans" />}
      />
      {plans.length === 0 ? (
        <EmptyBlock>No plan yet.</EmptyBlock>
      ) : (
        <ul className="flex flex-col">
          {plans.map((p) => (
            <li
              key={p.planId}
              className="border-rule flex flex-wrap items-center justify-between gap-x-3 gap-y-1.5 border-b py-2.5 first:pt-0 last:border-0"
            >
              <span className="flex min-w-0 items-center gap-2 text-sm">
                <Icon name="calendar" className="text-muted size-4" />
                <Link
                  to={planDetailPath(p.planId)}
                  className="truncate font-medium underline-offset-2 hover:underline"
                >
                  {p.planName}
                </Link>
                {p.autoAdded && <AutoAddedMark />}
                {p.status === 'paused' && <Badge tone="neutral">Paused</Badge>}
                {p.status === 'pending_approval' && <Badge tone="warning">Waiting</Badge>}
              </span>
              <span className="flex flex-wrap items-center gap-1.5">
                <TreePill
                  icon="clock"
                  value={p.frequency === 1 ? p.frequencyType : `${p.frequency} ${p.frequencyType}s`}
                  label="Repeats every"
                />
                <TreePill
                  icon="calendar"
                  value={p.nextDueDate ? formatDate(p.nextDueDate) : '—'}
                  label="Next due"
                />
                {p.technicianName && (
                  <TreePill icon="wrench" value={p.technicianName} label="Technician" />
                )}
              </span>
            </li>
          ))}
        </ul>
      )}
    </Card>
  )
}

function Row({ icon, label, children }: { icon?: IconName; label: string; children: ReactNode }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-muted flex items-center gap-2">
        {icon && <Icon name={icon} className="size-3.5" />}
        {label}
      </dt>
      <dd className="text-right">{children}</dd>
    </div>
  )
}

const Dash = () => <span className="text-muted">—</span>
