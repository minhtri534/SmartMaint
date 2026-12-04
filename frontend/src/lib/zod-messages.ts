import { z } from 'zod'

/**
 * Plain messages for the rules a schema leaves without one (BM02 defect W1-14: a code over 20 characters showed zod's
 * own "Too big: expected string to have <=20 characters"). A message written on the rule itself still wins.
 */
export function initZodMessages() {
  z.config({
    customError: (issue) => {
      const count = (n: number | bigint, one: string) => `${n} ${one}${Number(n) === 1 ? '' : 's'}`
      if (issue.code === 'too_big') {
        if (issue.origin === 'string') return `At most ${count(issue.maximum, 'character')}.`
        if (issue.origin === 'array') return `At most ${count(issue.maximum, 'item')}.`
        if (issue.origin === 'number') return `At most ${issue.maximum}.`
      }
      if (issue.code === 'too_small') {
        if (issue.origin === 'string') return `At least ${count(issue.minimum, 'character')}.`
        if (issue.origin === 'array') return `Choose at least ${issue.minimum}.`
        if (issue.origin === 'number') return issue.inclusive ? `At least ${issue.minimum}.` : `More than ${issue.minimum}.`
      }
      return undefined // zod's own message
    },
  })
}
