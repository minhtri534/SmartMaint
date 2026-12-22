import type { AssetInfo, AssetTracking, RoomKind } from '@/features/asset-changes/types'
import type { FrequencyUnit, PlanStatus } from '@/features/maintenance/types'

/** Mirrors backend Modules/Assets/Dtos. ERD: Assets (+ NOT IN ERD v5 RetiredAt). */

export interface AssetLocation {
  buildingId: number
  buildingName: string
  floorName: string
  roomId: number
  roomName: string
  floorId: number
  roomKind: RoomKind
}

export interface AssetSummary {
  id: number
  name: string
  typeId: number
  typeName: string
  categoryName: string
  manufacturerName: string | null
  location: AssetLocation
  /** yyyy-MM-dd */
  warrantyEndDate: string | null
  underWarranty: boolean
  /** Only the manufacturer may service it (E4). */
  hasCopyright: boolean
  retiredAt: string | null
  openCases: number
  /** Council 21/12: a bulk type is kept as lots; quantity is 1 for an item. */
  tracking: AssetTracking
  quantity: number
  info: AssetInfo | null
}

/** 'propose_change': staff of the building, put the asset in a change list (meeting note 18/11). */
export type AssetAction = 'propose_change'

/** A case of the asset (G5). Status values as in features/cases. */
export interface AssetCase {
  id: number
  code: string
  /** null: a case of a building you do not look after (the asset was moved from there). */
  title: string | null
  status: string
  submittedAt: string
  closedAt: string | null
}

export interface AssetDetail extends AssetSummary {
  manufacturerId: number | null
  createdAt: string
  caseCount: number
  /** Null for the Administrator: no case content (BR-11). */
  history: AssetCase[] | null
  /** F1 page 3 / F5: repairs in the last 12 months; from 3 the asset "fails often". */
  repairsLast12Months: number
  frequentFailure: boolean
  allowedActions: AssetAction[]
  /** Council 21/12: the maintenance plans it is on. Staff and managers only (absent / null for other roles). */
  plans?: AssetPlan[] | null
}

/** A maintenance plan the asset is on; nextDueDate is empty while the plan waits for approval or after its end. */
export interface AssetPlan {
  planId: number
  planName: string
  status: PlanStatus
  frequency: number
  frequencyType: FrequencyUnit
  nextDueDate: string | null
  technicianName: string | null
  /** It joined the plan on its own when it was approved. */
  autoAdded: boolean
}

export interface AssetPage {
  items: AssetSummary[]
  page: number
  pageSize: number
  totalCount: number
}

export type AssetListStatus = 'InService' | 'OpenCase' | 'Retired'

export interface AssetFilters {
  buildingId?: number
  roomId?: number
  categoryId?: number
  typeId?: number
  search?: string
  includeRetired?: boolean
  status?: AssetListStatus
  /** name_asc, name_desc, warranty_asc or warranty_desc */
  sort?: string
  page: number
}

export interface QrTarget {
  id: number
  name: string
  location: AssetLocation
  isRetired: boolean
  canReport: boolean
  canOpenDetail: boolean
}

/** Reference data. */
export interface AssetTypeOption {
  id: number
  name: string
  categoryId: number
  categoryName: string
}

export interface ManufacturerOption {
  id: number
  name: string
}

export interface PlaceOption {
  id: number
  name: string
  floors: {
    id: number
    name: string
    rooms: { id: number; name: string }[]
  }[]
}
