/** ERD: Notifications(UserID, Details, TimeSent). As drawn there is no "read" flag. */
export interface AppNotification {
  id: number
  details: string
  sentAt: string
  /** The case it is about (02/12); null for plans and change lists, and on old rows. */
  caseId: number | null
}

export interface NotificationPage {
  items: AppNotification[]
  page: number
  pageSize: number
  totalCount: number
}
