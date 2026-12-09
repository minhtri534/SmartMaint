/*
 * Remembers which account signed out last in this browser tab. The sign-in page sends a user back to the page they
 * were on only when no one signed out here yet (a link opened while signed out) or the same account signs in again
 * (session expired, password changed). Another account goes to its own home instead: the old page may belong to
 * another role and would show 403 (bug report 09/12).
 * Kept in sessionStorage so a reload of the sign-in page keeps it; a new tab starts empty.
 */
const KEY = 'smartmaint.lastAccountId'

export const lastAccount = {
  remember(accountId: number) {
    sessionStorage.setItem(KEY, String(accountId))
  },
  /** True when a different account signed out last in this tab. */
  wasAnother(accountId: number) {
    const last = sessionStorage.getItem(KEY)
    return last !== null && last !== String(accountId)
  },
}
