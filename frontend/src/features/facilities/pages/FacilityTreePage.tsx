import { useState, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router'
import { assetChangeDraftPath, paths } from '@/app/paths'
import { useAuth } from '@/features/auth'
import {
  EmptyBlock,
  ErrorBlock,
  Icon,
  LinkButton,
  LoadingBlock,
  PageHeader,
  SearchInput,
  sortRows,
} from '@/shared/ui'
import { useFacilityTree } from '../hooks'
import type { BuildingNode, RoomNode } from '../types'
import { RoomKindLegend, TreeDot, TreePill, TreeTile } from '../components/TreeLook'

const roomsOf = (b: BuildingNode) => b.floors.flatMap((f) => f.rooms)
const assetsIn = (rooms: RoomNode[]) => rooms.reduce((n, r) => n + r.assetCount, 0)
const count = (n: number, noun: string) => `${n} ${noun}${n === 1 ? '' : 's'}`

/**
 * AST-01 Buildings, one level at a time (meeting note 18/11): the buildings, then the floors of the chosen building,
 * then the rooms of the chosen floor. The level is in the URL, so Back and a reload keep it. Read only: staff and
 * managers see their own buildings, the Administrator all. Buildings, floors, rooms and assets change only through a
 * staff change list a manager approves (meeting note 18/11, tree version 24/11): the staff get "Propose changes".
 */
export function FacilityTreePage() {
  const { user } = useAuth()
  const tree = useFacilityTree()
  const [params] = useSearchParams()
  const [search, setSearch] = useState('')
  const isStaff = user?.role === 'staff'

  const buildings = tree.data ?? []
  const building = buildings.find((b) => String(b.id) === params.get('building'))
  const floor = building?.floors.find((f) => String(f.id) === params.get('floor'))

  // The search and the order apply to the level on screen.
  const level = floor?.id ?? building?.id ?? 0
  const [seenLevel, setSeenLevel] = useState(level)
  if (seenLevel !== level) {
    setSeenLevel(level)
    setSearch('')
  }
  const words = search.trim().toLowerCase()
  const pick = <T,>(rows: readonly T[], name: (row: T) => string) =>
    sortRows(
      rows.filter((r) => !words || name(r).toLowerCase().includes(words)),
      null,
      { name },
    )
  const shownRooms = pick(floor?.rooms ?? [], (r) => r.roomNumber)
  const shownFloors = pick(building?.floors ?? [], (f) => f.name)
  const shownBuildings = pick(buildings, (b) => b.name)
  const noMatch = <EmptyBlock>{`Nothing matches “${search}”.`}</EmptyBlock>

  const crumbs = building && (
    <nav aria-label="Location" className="flex flex-wrap items-center gap-1">
      <Link to={paths.facilities} className="hover:text-ink">
        Buildings
      </Link>
      {floor && (
        <>
          <Icon name="back" className="size-3.5 rotate-180" />
          <Link to={`${paths.facilities}?building=${building.id}`} className="hover:text-ink">
            {building.name}
          </Link>
        </>
      )}
    </nav>
  )

  const header = floor ? (
    <PageHeader
      above={crumbs}
      title={floor.name}
      description={`${building!.name}, ${count(floor.rooms.length, 'room')}, ${count(assetsIn(floor.rooms), 'asset')} in service`}
      actions={
        isStaff && (
          <LinkButton
            variant="primary"
            to={assetChangeDraftPath({ buildingId: building!.id, floorId: floor.id })}
          >
            Propose changes
          </LinkButton>
        )
      }
    />
  ) : building ? (
    <PageHeader
      above={crumbs}
      title={building.name}
      description={`${building.address ?? 'No address'}, ${count(building.floors.length, 'floor')}, ${count(roomsOf(building).length, 'room')}`}
      actions={
        isStaff && (
          <LinkButton variant="primary" to={assetChangeDraftPath({ buildingId: building.id })}>
            Propose changes
          </LinkButton>
        )
      }
    />
  ) : (
    <PageHeader
      title="Buildings"
      description={
        tree.data
          ? `${count(buildings.length, 'building')}, ${count(buildings.flatMap(roomsOf).length, 'room')}, ${count(assetsIn(buildings.flatMap(roomsOf)), 'asset')} in service`
          : undefined
      }
      actions={
        isStaff && (
          <LinkButton variant="primary" to={assetChangeDraftPath()}>
            Propose changes
          </LinkButton>
        )
      }
    />
  )

  return (
    <div className="flex flex-col gap-5">
      {header}

      {building && !floor && <BuildingSpecs building={building} />}

      {tree.data && buildings.length > 0 && (
        <SearchInput
          label={`Search ${floor ? 'rooms' : building ? 'floors' : 'buildings'}`}
          placeholder={`Search ${floor ? 'rooms' : building ? 'floors' : 'buildings'}`}
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
      )}

      {tree.isPending ? (
        <LoadingBlock rows={6} />
      ) : tree.error ? (
        <ErrorBlock
          what="the buildings"
          message={tree.error.message}
          onRetry={() => void tree.refetch()}
        />
      ) : floor ? (
        floor.rooms.length === 0 ? (
          <EmptyBlock>No room on this floor yet.</EmptyBlock>
        ) : shownRooms.length === 0 ? (
          noMatch
        ) : (
          <div className="flex flex-col gap-3">
            <TreeList>
              {shownRooms.map((r) => (
                <TreeItem
                  key={r.id}
                  to={isStaff ? undefined : `${paths.assets}?roomId=${r.id}`}
                  tile={<TreeTile kind={r.kind} />}
                  name={r.roomNumber}
                  alert={r.openCases > 0}
                  pills={[<TreePill key="a" icon="box" value={r.assetCount} label="Assets" />]}
                />
              ))}
            </TreeList>
            <RoomKindLegend />
          </div>
        )
      ) : building ? (
        building.floors.length === 0 ? (
          <EmptyBlock>No floor in this building yet.</EmptyBlock>
        ) : shownFloors.length === 0 ? (
          noMatch
        ) : (
          <TreeList>
            {shownFloors.map((f) => (
              <TreeItem
                key={f.id}
                to={`${paths.facilities}?building=${building.id}&floor=${f.id}`}
                tile={<TreeTile level="floor" />}
                name={f.name}
                alert={f.rooms.some((r) => r.openCases > 0)}
                pills={[
                  <TreePill key="r" icon="door" value={f.rooms.length} label="Rooms" />,
                  <TreePill key="a" icon="box" value={assetsIn(f.rooms)} label="Assets" />,
                ]}
              />
            ))}
          </TreeList>
        )
      ) : buildings.length === 0 ? (
        <EmptyBlock>
          {user?.role === 'admin'
            ? 'No building yet: the staff add them in a setup request.'
            : 'No building is assigned to you.'}
        </EmptyBlock>
      ) : shownBuildings.length === 0 ? (
        noMatch
      ) : (
        <TreeList>
          {shownBuildings.map((b) => (
            <TreeItem
              key={b.id}
              to={`${paths.facilities}?building=${b.id}`}
              tile={<TreeTile level="building" />}
              name={b.name}
              alert={roomsOf(b).some((r) => r.openCases > 0)}
              pills={[
                <TreePill key="f" icon="layers" value={b.floors.length} label="Floors" />,
                <TreePill key="r" icon="door" value={roomsOf(b).length} label="Rooms" />,
                <TreePill key="a" icon="box" value={assetsIn(roomsOf(b))} label="Assets" />,
              ]}
            />
          ))}
        </TreeList>
      )}
    </div>
  )
}

/** The same table at each of the three levels: a name, what it holds, the Administrator's building actions. */
function TreeList({ children }: { children: ReactNode }) {
  return (
    <ul className="border-border bg-surface rounded-card flex flex-col overflow-hidden border">
      {children}
    </ul>
  )
}

/** One row of the tree (council 21/12, look E): icon tile, name, icon + number pills, a red dot for an open case. */
function TreeItem({
  to,
  tile,
  name,
  alert,
  pills,
}: {
  to?: string
  tile: ReactNode
  name: string
  alert: boolean
  pills: ReactNode[]
}) {
  const body = (
    <>
      {tile}
      <span className="text-ink min-w-0 flex-1 truncate font-medium underline-offset-2 group-hover:underline">
        {name}
      </span>
      {alert && <TreeDot tone="alert" label="Open case inside" />}
      {pills}
      {to && <Icon name="chevron" className="text-muted size-4" />}
    </>
  )
  return (
    <li className="border-rule border-b last:border-0">
      {to ? (
        <Link to={to} className="group flex min-h-16 items-center gap-3 px-4 py-2">
          {body}
        </Link>
      ) : (
        <div className="flex min-h-16 items-center gap-3 px-4 py-2">{body}</div>
      )}
    </li>
  )
}

/** Council 21/12: the building's specs; floors, rooms and lifts are counted by the server. */
function BuildingSpecs({ building: b }: { building: BuildingNode }) {
  const items: [string, string][] = [
    ['Area', b.areaM2 != null ? `${b.areaM2.toLocaleString('en-US')} m²` : '—'],
    ['In use since', b.yearInUse != null ? String(b.yearInUse) : '—'],
    ['Floors', String(b.floorCount)],
    ['Basements', b.basementFloors != null ? String(b.basementFloors) : '—'],
    ['Rooms', String(b.roomCount)],
    ['Lifts', String(b.liftCount)],
    ['Stairs', b.stairCount != null ? String(b.stairCount) : '—'],
  ]
  return (
    <dl className="border-rule grid grid-cols-2 gap-x-6 gap-y-3 rounded-xl border p-4 sm:grid-cols-4 lg:grid-cols-7">
      {items.map(([label, value]) => (
        <div key={label}>
          <dt className="text-muted text-xs">{label}</dt>
          <dd className="text-ink text-lg font-semibold tabular-nums">{value}</dd>
        </div>
      ))}
    </dl>
  )
}
