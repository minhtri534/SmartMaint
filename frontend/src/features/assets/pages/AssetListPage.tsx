import { Link, useSearchParams } from 'react-router'
import { useKeptState } from '@/shared/utils/trail'
import { assetDetailPath, paths } from '@/app/paths'
import { TreePill, TreeTile } from '@/features/facilities'
import {
  Button,
  EmptyBlock,
  ErrorBlock,
  FilterSelect,
  Icon,
  LinkButton,
  LoadingBlock,
  PageHeader,
  SearchInput,
  SortHeader,
  type SortState,
} from '@/shared/ui'
import { formatDate } from '@/shared/utils/format'
import { assetIcon } from '../asset-icon'
import { AssetStatus } from '../components/AssetStatus'
import { useAssetList, useAssetTypes, usePlaces } from '../hooks'
import type { AssetFilters, AssetListStatus } from '../types'

/** AST-02 Asset list. Question: "What is installed where, and what is broken or out of warranty?" */
export function AssetListPage() {
  const [params] = useSearchParams()
  const [filters, setFilters] = useKeptState<AssetFilters>('filters', {
    page: 1,
    includeRetired: true,
    roomId: Number(params.get('roomId')) || undefined,
  })
  const assets = useAssetList(filters)
  const types = useAssetTypes()
  const places = usePlaces()
  const categories = [
    ...new Map(types.data?.map((t) => [t.categoryId, t.categoryName]) ?? []).entries(),
  ]
  const set = (patch: Partial<AssetFilters>) => setFilters((f) => ({ ...f, ...patch, page: 1 }))

  // The server sorts: the list comes in pages.
  const [sortKey, sortDir] = (filters.sort ?? '').split('_')
  const sort = sortKey ? ({ key: sortKey, dir: sortDir } as SortState<'name' | 'warranty'>) : null
  const toggleSort = (key: 'name' | 'warranty') =>
    set({ sort: `${key}_${sort?.key === key && sort.dir === 'asc' ? 'desc' : 'asc'}` })

  const data = assets.data
  const lastPage = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1
  const broken = data?.items.filter((a) => a.openCases > 0).length ?? 0
  const roomName = filters.roomId
    ? places.data
        ?.flatMap((b) => b.floors.flatMap((f) => f.rooms.map((r) => ({ ...r, b: b.name }))))
        .find((r) => r.id === filters.roomId)
    : undefined

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Assets"
        description={
          data && (
            <span className="flex flex-wrap items-center gap-1.5">
              <TreePill icon="box" value={data.totalCount} label="Assets" />
              {broken > 0 && (
                <TreePill icon="wrench" value={broken} label="With an open case, this page" />
              )}
            </span>
          )
        }
        // Meeting note 18/11: no "New asset" or "Import" here any more; the staff propose changes in a change list.
        actions={
          <LinkButton to={paths.qrLabels}>
            <Icon name="qr" /> QR labels
          </LinkButton>
        }
      />

      {/* One 32px filter row, like Cases (16/11): search, the narrowing filters, then the status. */}
      <div className="flex flex-wrap items-center gap-2 text-sm">
        <SearchInput
          label="Search assets"
          placeholder="Search"
          value={filters.search ?? ''}
          onChange={(e) => set({ search: e.target.value || undefined })}
        />
        <FilterSelect
          label="Building"
          value={String(filters.buildingId ?? '')}
          onChange={(e) =>
            set({ buildingId: Number(e.target.value) || undefined, roomId: undefined })
          }
        >
          <option value="">All</option>
          {places.data?.map((b) => (
            <option key={b.id} value={b.id}>
              {b.name}
            </option>
          ))}
        </FilterSelect>
        <FilterSelect
          label="Category"
          value={String(filters.categoryId ?? '')}
          onChange={(e) =>
            set({ categoryId: Number(e.target.value) || undefined, typeId: undefined })
          }
        >
          <option value="">All</option>
          {categories.map(([id, name]) => (
            <option key={id} value={id}>
              {name}
            </option>
          ))}
        </FilterSelect>
        <FilterSelect
          label="Type"
          value={String(filters.typeId ?? '')}
          onChange={(e) => set({ typeId: Number(e.target.value) || undefined })}
        >
          <option value="">All</option>
          {types.data
            ?.filter((t) => !filters.categoryId || t.categoryId === filters.categoryId)
            .map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
        </FilterSelect>
        <FilterSelect
          label="Status"
          value={filters.status ?? ''}
          onChange={(e) => set({ status: (e.target.value || undefined) as AssetListStatus })}
        >
          <option value="">All</option>
          <option value="InService">In service</option>
          <option value="OpenCase">Open case</option>
          <option value="Retired">Retired</option>
        </FilterSelect>
        {filters.roomId && (
          <button
            type="button"
            aria-label="Show every room"
            title="Show every room"
            onClick={() => set({ roomId: undefined })}
            className="bg-pill-accent-bg text-pill-accent-ink flex h-8 items-center gap-1.5 rounded-full px-3 text-xs font-semibold"
          >
            <Icon name="pin" className="size-3.5" />
            {roomName ? `${roomName.b} · ${roomName.name}` : 'Room'}
            <Icon name="close" className="size-3.5" />
          </button>
        )}
      </div>

      {assets.isPending ? (
        <LoadingBlock rows={8} />
      ) : assets.error ? (
        <ErrorBlock
          what="the assets"
          message={assets.error.message}
          onRetry={() => void assets.refetch()}
        />
      ) : data!.items.length === 0 ? (
        <EmptyBlock>No asset.</EmptyBlock>
      ) : (
        <>
          <table className="hidden w-full text-left text-sm md:table">
            <thead>
              <tr className="border-border text-muted border-b text-xs">
                <SortHeader sortKey="name" sort={sort} onSort={toggleSort}>
                  Asset
                </SortHeader>
                <th className="h-9 pr-4 font-normal">Place</th>
                <th className="h-9 pr-4 font-normal">Status</th>
                <SortHeader
                  sortKey="warranty"
                  sort={sort}
                  onSort={toggleSort}
                  align="right"
                  className="pr-0"
                >
                  Warranty
                </SortHeader>
              </tr>
            </thead>
            <tbody>
              {data!.items.map((a) => (
                <tr key={a.id} className="border-rule border-b last:border-0">
                  <td className="py-2 pr-4">
                    <Link to={assetDetailPath(a.id)} className="group flex items-center gap-3">
                      <TreeTile icon={assetIcon(`${a.categoryName} ${a.typeName}`)} />
                      <span className="min-w-0">
                        <span className="text-ink block truncate font-medium underline-offset-2 group-hover:underline">
                          {a.name}
                        </span>
                        <span className="text-muted block truncate text-[13px]">{a.typeName}</span>
                      </span>
                      {a.quantity > 1 && (
                        <TreePill icon="layers" value={`×${a.quantity}`} label="Lot" />
                      )}
                    </Link>
                  </td>
                  <td className="py-2 pr-4">
                    <span
                      className="flex items-center gap-1.5"
                      title={`${a.location.buildingName} · ${a.location.floorName} · ${a.location.roomName}`}
                    >
                      <Icon name="pin" className="text-muted size-3.5" />
                      {a.location.buildingName} · {a.location.roomName}
                    </span>
                  </td>
                  <td className="py-2 pr-4">
                    <AssetStatus a={a} />
                  </td>
                  <td className="text-muted py-2 text-right tabular-nums">
                    {a.warrantyEndDate ? formatDate(a.warrantyEndDate) : '—'}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>

          <ul className="flex flex-col md:hidden">
            {data!.items.map((a) => (
              <li key={a.id} className="border-rule border-b py-2 last:border-0">
                <Link to={assetDetailPath(a.id)} className="flex items-center gap-3">
                  <TreeTile icon={assetIcon(`${a.categoryName} ${a.typeName}`)} />
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-medium">{a.name}</span>
                    <span className="text-muted block truncate text-[13px]">
                      {a.location.buildingName} · {a.location.roomName}
                    </span>
                  </span>
                  <AssetStatus a={a} />
                </Link>
              </li>
            ))}
          </ul>

          {lastPage > 1 && (
            <Pager
              page={filters.page}
              lastPage={lastPage}
              onPage={(page) => setFilters((f) => ({ ...f, page }))}
            />
          )}
        </>
      )}
    </div>
  )
}

/** Page n / last with two arrow buttons. */
function Pager({
  page,
  lastPage,
  onPage,
}: {
  page: number
  lastPage: number
  onPage: (page: number) => void
}) {
  return (
    <div className="flex items-center justify-end gap-1 text-sm">
      <Button
        variant="ghost"
        aria-label="Previous page"
        title="Previous page"
        className="w-8 px-0"
        disabled={page <= 1}
        onClick={() => onPage(page - 1)}
      >
        <Icon name="back" />
      </Button>
      <span className="text-muted tabular-nums">
        {page} / {lastPage}
      </span>
      <Button
        variant="ghost"
        aria-label="Next page"
        title="Next page"
        className="w-8 px-0"
        disabled={page >= lastPage}
        onClick={() => onPage(page + 1)}
      >
        <Icon name="chevron" />
      </Button>
    </div>
  )
}
