import { useSearchParams } from 'react-router'
import { assetChangeDraftPath } from '@/app/paths'
import { useAuth } from '@/features/auth'
import { ChangeTree } from '@/features/asset-changes/components/ChangeTree'
import { EmptyBlock, ErrorBlock, LinkButton, LoadingBlock, PageHeader } from '@/shared/ui'
import { useFacilityTree } from '../hooks'
import type { BuildingNode } from '../types'

const roomsOf = (b: BuildingNode) => b.floors.flatMap((f) => f.rooms)
const count = (n: number, noun: string) => `${n} ${noun}${n === 1 ? '' : 's'}`

/**
 * AST-01 Buildings as a file explorer (team note 23/12): buildings, floors, rooms and assets in one tree, the details of
 * the selected one beside it. Read only: staff and managers see their own buildings, the Administrator all. Everything
 * changes through a setup request a manager approves: the staff get "Propose changes", opened at the selected place.
 */
export function FacilityTreePage() {
  const { user } = useAuth()
  const tree = useFacilityTree()
  const [params] = useSearchParams()
  const isStaff = user?.role === 'staff'
  const buildings = tree.data ?? []
  const rooms = buildings.flatMap(roomsOf)
  const idOf = (key: string) => Number(params.get(key)?.replace(/^\D/, '')) || undefined

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Buildings"
        description={
          tree.data
            ? `${count(buildings.length, 'building')}, ${count(rooms.length, 'room')}, ${count(
                rooms.reduce((n, r) => n + r.assetCount, 0),
                'asset',
              )} in service`
            : undefined
        }
        actions={
          isStaff && (
            <LinkButton
              variant="primary"
              to={assetChangeDraftPath({
                buildingId: idOf('building'),
                floorId: idOf('floor'),
                roomId: idOf('room'),
              })}
            >
              Propose changes
            </LinkButton>
          )
        }
      />
      {tree.isPending ? (
        <LoadingBlock rows={6} />
      ) : tree.error ? (
        <ErrorBlock
          what="the buildings"
          message={tree.error.message}
          onRetry={() => void tree.refetch()}
        />
      ) : buildings.length === 0 ? (
        <EmptyBlock>
          {user?.role === 'admin'
            ? 'No building yet: the staff add them in a setup request.'
            : 'No building is assigned to you.'}
        </EmptyBlock>
      ) : (
        <ChangeTree tree={buildings} lines={[]} types={[]} makers={[]} assetLinks={!isStaff} />
      )}
    </div>
  )
}
