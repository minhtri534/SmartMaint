import type { ComponentProps, ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import {
  assetChangeDraftPath,
  caseDetailPath,
  facilityPath,
  paths,
  qrLandingPath,
} from '@/app/paths'
import { useAuth } from '@/features/auth'
import { StatusBadge } from '@/features/cases'
import {
  Badge,
  Card,
  CardHeader,
  EmptyBlock,
  ErrorBlock,
  LinkButton,
  LoadingBlock,
  PageHeader,
} from '@/shared/ui'
import { formatAssetCode } from '@/shared/utils/asset-code'
import { formatDate, formatDateTime } from '@/shared/utils/format'
import { QrCode } from '../components/QrCode'
import { qrUrl } from '../qr-url'
import { useAsset } from '../hooks'
import type { AssetDetail } from '../types'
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

  const repairs = a.caseCount
  const finding = [
    a.retiredAt ? `retired on ${formatDate(a.retiredAt)}` : null,
    `${repairs} ${repairs === 1 ? 'case' : 'cases'} so far`,
    a.openCases > 0 ? `${a.openCases} still open` : null,
    a.frequentFailure ? `${a.repairsLast12Months} repairs in 12 months` : null,
    a.warrantyEndDate
      ? a.underWarranty
        ? `under warranty until ${formatDate(a.warrantyEndDate)}`
        : 'warranty ended'
      : null,
  ].filter(Boolean)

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
          <>
            <span className="font-mono">{formatAssetCode(a.id)}</span> · {a.typeName}:{' '}
            {finding.join(', ')}.
          </>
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
              Propose a change
            </LinkButton>
          )
        }
      />

      <div className="grid gap-5 md:grid-cols-[minmax(0,1fr)_220px]">
        <Card>
          <CardHeader title="Asset" aside={<AssetStatus a={a} />} />
          <dl className="flex flex-col gap-3 text-sm">
            <Row label="Type">
              {a.categoryName} · {a.typeName}
            </Row>
            <Row label="Manufacturer">{a.manufacturerName ?? <Dash />}</Row>
            <Row label="Serviced by">
              {a.hasCopyright ? 'The manufacturer only' : 'Our technicians'}
            </Row>
            <Row label="Warranty until">
              {a.warrantyEndDate ? formatDate(a.warrantyEndDate) : <Dash />}
            </Row>
            {a.quantity > 1 && <Row label="Quantity">{a.quantity} (one lot, one code)</Row>}
            {a.info?.model && <Row label="Model">{a.info.model}</Row>}
            {a.info?.serialNumber && <Row label="Serial number">{a.info.serialNumber}</Row>}
            {a.info?.yearMade && <Row label="Year made">{a.info.yearMade}</Row>}
            {a.info?.installDate && (
              <Row label="Installed on">{formatDate(a.info.installDate)}</Row>
            )}
            <Row label="Building">{a.location.buildingName}</Row>
            <Row label="Room">
              {a.location.floorName} · {a.location.roomName}
              <span className="text-muted"> ({ROOM_KIND_LABELS[a.location.roomKind]})</span>
            </Row>
            <Row label="Added">{formatDateTime(a.createdAt)}</Row>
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
            <p className="text-muted text-sm">A retired asset has no working label.</p>
          ) : (
            <div className="flex flex-col items-center gap-2">
              <QrCode text={qrUrl(qrLandingPath(a.id))} label={`QR code for ${a.name}`} />
              <Link
                to={`${paths.qrLabels}?assetId=${a.id}`}
                className="text-sm underline-offset-2 hover:underline"
              >
                Print label
              </Link>
            </div>
          )}
        </Card>
      </div>

      <Card>
        <CardHeader
          title="Repair history"
          aside={
            a.frequentFailure ? (
              <Badge tone="warning">Fails often</Badge>
            ) : (
              `${a.caseCount} in total`
            )
          }
        />
        {a.history === null ? (
          <p className="text-muted text-sm">Case content is not shown to the Administrator.</p>
        ) : a.history.length === 0 ? (
          <EmptyBlock>No case for this asset yet.</EmptyBlock>
        ) : (
          <ul className="flex flex-col">
            {a.history.map((c) => (
              <li
                key={c.id}
                className="border-rule flex items-start justify-between gap-3 border-b py-2.5 first:pt-0 last:border-0"
              >
                <div className="min-w-0 text-sm">
                  <Link
                    to={caseDetailPath(c.id)}
                    className="font-medium underline-offset-2 hover:underline"
                  >
                    {c.title}
                  </Link>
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

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-muted">{label}</dt>
      <dd className="text-right">{children}</dd>
    </div>
  )
}

const Dash = () => <span className="text-muted">—</span>
