// Public API of the facilities feature (F1, Huy).
export { FacilityTreePage } from './pages/FacilityTreePage'
// Read by the staff / manager Home (floor map of open cases).
export { useFacilityTree } from './hooks'
export type { BuildingNode } from './types'
export { facilityKeys } from './api'
// The tree look (council 21/12, look E), reused for compact icon + number rows elsewhere.
export { TreeDot, TreePill, TreeTile } from './components/TreeLook'
