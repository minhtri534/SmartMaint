import { useState } from 'react'
import { Button, Dialog, Icon } from '@/shared/ui'
import { useFloorPlan } from '../hooks'

/** The floor plan as a small picture; a click opens it large (team note 23/12). */
export function FloorPlanImage({ url, floor }: { url: string; floor: string }) {
  const [open, setOpen] = useState(false)
  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        className="border-rule hover:border-control block w-full overflow-hidden rounded-lg border bg-white"
      >
        <img
          src={url}
          alt={`Floor plan of ${floor}, open it large`}
          className="max-h-52 w-full object-contain"
        />
      </button>
      <PlanDialog url={open ? url : null} title={floor} onClose={() => setOpen(false)} />
    </>
  )
}

/** The plan of a floor that is stored; nothing while it has none. */
export function FloorPlanView({ floorId, floor }: { floorId: number; floor: string }) {
  const plan = useFloorPlan(floorId)
  if (plan.error) return <p className="text-muted text-sm">The floor plan could not be loaded.</p>
  return plan.data?.url ? <FloorPlanImage url={plan.data.url} floor={floor} /> : null
}

/** On a case: where the room is, on the plan of its floor. */
export function FloorPlanButton({ floorId }: { floorId: number }) {
  const [open, setOpen] = useState(false)
  const plan = useFloorPlan(open ? floorId : null)
  return (
    <>
      <Button variant="secondary" loading={open && plan.isPending} onClick={() => setOpen(true)}>
        <Icon name="layers" /> Floor plan
      </Button>
      {open && plan.data && (
        <PlanDialog
          url={plan.data.url}
          title={`${plan.data.floorName}, ${plan.data.buildingName}`}
          onClose={() => setOpen(false)}
        />
      )}
      {open && plan.error && (
        <Dialog open onClose={() => setOpen(false)} title="Floor plan">
          <p className="text-sm">{plan.error.message}</p>
        </Dialog>
      )}
    </>
  )
}

function PlanDialog({
  url,
  title,
  onClose,
}: {
  url: string | null
  title: string
  onClose: () => void
}) {
  if (!url) return null
  return (
    <Dialog open onClose={onClose} title={title} wide>
      <a href={url} target="_blank" rel="noreferrer" title="Open in a new tab">
        <img
          src={url}
          alt={`Floor plan of ${title}`}
          className="max-h-[65vh] w-full rounded-lg bg-white object-contain"
        />
      </a>
      <div className="flex justify-end">
        <Button variant="ghost" onClick={onClose}>
          Close
        </Button>
      </div>
    </Dialog>
  )
}
