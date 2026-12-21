import { Navigate, useParams } from 'react-router'
import { assetDetailPath, paths, reportFromQrPath } from '@/app/paths'
import { useAuth } from '@/features/auth'
import { Card, Icon, type IconName, LinkButton, LoadingBlock, PageHeader } from '@/shared/ui'
import { useQrTarget } from '../hooks'

/**
 * AST-07 QR landing: decides where a scanned label sends the person. A customer -> the report form with the room and
 * asset filled in; staff / manager / admin of that building -> the asset; anything else -> one sentence why.
 */
export function QrLandingPage() {
  const { id } = useParams()
  const { user } = useAuth()
  const target = useQrTarget(Number(id))

  if (target.isPending) return <LoadingBlock rows={2} />
  if (target.error)
    return (
      <Explain icon="qr" title="Unknown label" text="No asset has this label. Tell the staff." />
    )

  const t = target.data
  if (t.isRetired)
    return <Explain icon="close" title={t.name} text="Retired: this label no longer works." />
  if (t.canReport) return <Navigate to={reportFromQrPath(t.location.roomId, t.id)} replace />
  if (t.canOpenDetail) return <Navigate to={assetDetailPath(t.id)} replace />

  const where = `${t.location.buildingName} · ${t.location.floorName} · ${t.location.roomName}`
  const text =
    user?.role === 'technician' ? 'Your work is in My work orders.' : 'Not one of your buildings.'
  return <Explain icon="pin" title={t.name} where={where} text={text} />
}

function Explain({
  icon,
  title,
  where,
  text,
}: {
  icon: IconName
  title: string
  where?: string
  text: string
}) {
  return (
    <div className="flex max-w-[560px] flex-col gap-5">
      <PageHeader title={title} />
      <Card>
        {where && (
          <p className="text-muted mb-2 flex items-center gap-2 text-sm">
            <Icon name={icon} /> {where}
          </p>
        )}
        <p className="flex items-center gap-2 text-sm">
          {!where && <Icon name={icon} className="text-muted" />}
          {text}
        </p>
        <LinkButton className="mt-4" to={paths.home}>
          <Icon name="home" /> Home
        </LinkButton>
      </Card>
    </div>
  )
}
