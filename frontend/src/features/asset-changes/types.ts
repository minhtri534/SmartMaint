/**
 * Mirrors backend Modules/AssetChanges/Dtos (meeting note 18/11, decision 7; tree version 24/11): a staff member edits
 * buildings, floors, rooms and assets on the building tree; every edit is a line of their draft (saved after each
 * edit). A manager of the buildings it touches approves it (every line applied at once) or rejects it with a reason.
 */

export type ChangeListStatus = 'draft' | 'pending' | 'approved' | 'rejected'
export const CHANGE_LIST_STATUS_LABELS: Record<ChangeListStatus, string> = {
  draft: 'Draft',
  pending: 'Waiting',
  approved: 'Approved',
  rejected: 'Rejected',
}

export type ChangeKind =
  | 'add_building'
  | 'edit_building'
  | 'delete_building'
  | 'add_floor'
  | 'rename_floor'
  | 'delete_floor'
  | 'add_room'
  | 'rename_room'
  | 'delete_room'
  | 'add_asset'
  | 'edit_asset'
  | 'retire_asset'
  | 'delete_asset'

export const CHANGE_KIND_LABELS: Record<ChangeKind, string> = {
  add_building: 'New building',
  edit_building: 'Edit building',
  delete_building: 'Delete building',
  add_floor: 'New floor',
  rename_floor: 'Edit floor',
  delete_floor: 'Delete floor',
  add_room: 'New room',
  rename_room: 'Edit room',
  delete_room: 'Delete room',
  add_asset: 'New asset',
  edit_asset: 'Edit or move asset',
  retire_asset: 'Delete asset',
  delete_asset: 'Delete asset',
}

export type ChangeListAction = 'edit' | 'submit' | 'delete' | 'approve' | 'reject' | 'withdraw'

export interface PersonRef {
  id: number
  fullName: string
}

/** One line as the API takes it. */
export interface ChangeItemRequest {
  kind: ChangeKind
  /** "n1", "n2"… unique in the list. */
  key: string
  /** The key of the new building / floor / room line this line goes in. */
  parentKey: string | null
  buildingId: number | null
  floorId: number | null
  roomId: number | null
  assetId: number | null
  name: string | null
  address: string | null
  typeId: number | null
  manufacturerId: number | null
  hasCopyright: boolean | null
  /** yyyy-MM-dd */
  warrantyEndDate: string | null
  // Council 21/12: building specs (add / edit building), the kind of a room, an asset's own details. m² also for a room.
  areaM2?: number | null
  basementFloors?: number | null
  stairCount?: number | null
  yearInUse?: number | null
  roomKind?: RoomKind | null
  /** A lot of a bulk type (24 lights); an item is always 1. */
  quantity?: number | null
  serialNumber?: string | null
  model?: string | null
  /** yyyy-MM-dd (team note 23/12, before: only the year) */
  productionDate?: string | null
  /** yyyy-MM-dd */
  installDate?: string | null
  /** A new photo as a data URL, or the stored path ("assets/…") to keep it. Add / edit floor: the floor plan image. */
  photo?: string | null
  specs?: AssetSpec[] | null
  /** Edits: when the target was last changed, as the staff saw it; the server refuses to undo a newer change. */
  targetUpdatedAt?: string | null
}

export type RoomKind = 'leased' | 'common' | 'technical'
export const ROOM_KIND_LABELS: Record<RoomKind, string> = {
  leased: 'Leased',
  common: 'Common area',
  technical: 'Technical room',
}

/** Item = own code and QR, gets maintenance plans; bulk = one code per lot with a quantity. */
export type AssetTracking = 'item' | 'bulk'

export interface AssetSpec {
  name: string
  value: string
}

export interface AssetInfo {
  serialNumber: string | null
  model: string | null
  productionDate: string | null
  installDate: string | null
  photoPath: string | null
  photoUrl: string | null
  specs: AssetSpec[]
  /** Sent back as a line's targetUpdatedAt. */
  updatedAt?: string | null
}

/** Where the existing thing a line works on is now. */
export interface ChangePlace {
  buildingId: number
  floorId: number | null
  roomId: number | null
}

export interface ChangeItem extends ChangeItemRequest {
  id: number
  position: number
  typeName: string | null
  manufacturerName: string | null
  /** What the line changes, as it read when saved. */
  targetLabel: string | null
  at: ChangePlace | null
  /** Why it cannot be applied now; null = fine. */
  problem: string | null
  /** Shows the line's photo (signed for an hour). */
  photoUrl?: string | null
}

export interface ChangeListRequest {
  title: string
  note: string | null
  items: ChangeItemRequest[]
  /** The version the editor holds; an older one is refused (409 data.changed). */
  version?: number | null
}

export interface ChangeListSummary {
  id: number
  code: string
  title: string
  status: ChangeListStatus
  /** The buildings it touches, new ones included. */
  buildingNames: string[]
  itemCount: number
  staff: PersonRef
  reviewer: PersonRef | null
  updatedAt: string
  submittedAt: string | null
  reviewedAt: string | null
}

export interface ChangeListDetail extends ChangeListSummary {
  note: string | null
  rejectReason: string | null
  items: ChangeItem[]
  allowedActions: ChangeListAction[]
  /** Goes up with every save; sent back with a save, send, approval or rejection. */
  version: number
}

/** Reference data for the asset dialog. */
export interface AssetTypeOption {
  id: number
  name: string
  categoryName: string
  tracking: AssetTracking
}

export interface ManufacturerOption {
  id: number
  name: string
}

/** An asset of a room, from the asset register. */
export interface RoomAsset {
  id: number
  name: string
  typeId: number
  typeName: string
  categoryName: string
  manufacturerName: string | null
  hasCopyright: boolean
  warrantyEndDate: string | null
  openCases: number
  tracking: AssetTracking
  quantity: number
  info: AssetInfo | null
}
