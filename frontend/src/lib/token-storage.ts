const KEY = 'smartmaint.accessToken'

const read = (): string | null => {
  try {
    return localStorage.getItem(KEY)
  } catch {
    return null
  }
}

/** The account a token belongs to (claim "sub"). The browser only reads it; the API is what checks the token. */
function accountOf(token: string | null): string | null {
  try {
    const payload = token!.split('.')[1]!.replace(/-/g, '+').replace(/_/g, '/')
    return String((JSON.parse(atob(payload)) as { sub: unknown }).sub)
  } catch {
    return null
  }
}

/** Who is signed in on THIS tab. The stored token is shared by every tab, so it can become someone else's. */
let tabAccount = accountOf(read())

/** Access token persistence. Only AuthProvider, api-client and RealtimeBridge touch this. */
export const tokenStorage = {
  get: read,
  set: (token: string) => {
    tabAccount = accountOf(token)
    try {
      localStorage.setItem(KEY, token)
    } catch {
      // storage unavailable (private mode): the session lasts until the tab closes
    }
  },
  /** Signs this tab out. A token that another account stored from another tab is left alone. */
  clear: () => {
    const own = accountOf(read()) === tabAccount
    tabAccount = null
    if (!own) return
    try {
      localStorage.removeItem(KEY)
    } catch {
      // ignore
    }
  },
  /** What another tab did to the session since this tab signed in; null = nothing (a renewed token is fine). */
  changedElsewhere: (): 'signed_out' | 'other_account' | null => {
    if (tabAccount === null) return null
    const token = read()
    if (token === null) return 'signed_out'
    return accountOf(token) === tabAccount ? null : 'other_account'
  },
}
