import type { RoomKind } from '@/features/asset-changes/types'

/** Mirrors backend Modules/Facilities/Dtos. ERD: Buildings -> Floors -> Rooms. */
export interface RoomNode {
  id: number
  /** ERD: Rooms.RoomNumber ("501", "Lobby") */
  roomNumber: string
  assetCount: number
  /** Leased to a customer, a common area (lobby, corridor) or a technical room. */
  kind: RoomKind
  /** Cases not yet closed in the room (a red dot on the tree). */
  openCases: number
  areaM2: number | null
}

export interface FloorNode {
  id: number
  /** ERD: Floors.FloorNumber ("G", "5") */
  floorNumber: string
  /** "Floor 5" */
  name: string
  rooms: RoomNode[]
  /** Stored path of the floor plan image; its URL comes from GET /facilities/floors/{id}/plan. */
  planPath: string | null
}

export interface FloorPlan {
  floorId: number
  floorName: string
  buildingName: string
  /** Signed for an hour; null = no plan yet. */
  url: string | null
}

export interface BuildingNode {
  id: number
  name: string
  address: string | null
  floors: FloorNode[]
  // Council 21/12: specs typed by Admin / staff; the counts are worked out by the server.
  areaM2: number | null
  basementFloors: number | null
  stairCount: number | null
  yearInUse: number | null
  floorCount: number
  roomCount: number
  liftCount: number
}
