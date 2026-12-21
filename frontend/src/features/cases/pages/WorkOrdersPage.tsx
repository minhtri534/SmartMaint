import { PageHeader } from '@/shared/ui'
import { TreePill } from '@/features/facilities/components/TreeLook'
import { CaseListCard, type CaseTab } from '../components/CaseListCard'
import { AlertPill, PillRow } from '../components/CaseLook'
import { useAuth } from '@/features/auth'
import { useCases } from '../hooks'
import { isOverdue } from '../sla'
import type { CaseStatus, CaseSummary } from '../types'

// Meeting 07/11: a job given to me waits as "approved" until I accept it.
const WAITING: readonly CaseStatus[] = ['approved', 'reopened']
const IN_HAND: readonly CaseStatus[] = ['accepted', 'in_progress', 'on_hold']

/** Jobs to answer first, then overdue, then the nearest deadline. */
const byNextJob = (a: CaseSummary, b: CaseSummary) =>
  Number(WAITING.includes(b.status)) - Number(WAITING.includes(a.status)) ||
  Number(isOverdue(b)) - Number(isOverdue(a)) ||
  (a.dueAt ?? '').localeCompare(b.dueAt ?? '')

/**
 * TEC-02 My work orders (technician). Question: "What do I do next?"
 * Only cases currently assigned to me; jobs waiting for my answer come first.
 */
export function WorkOrdersPage() {
  const { user } = useAuth()
  const cases = useCases()
  const mine = (c: CaseSummary) => c.technician?.id === user?.id

  const tabs = [
    {
      value: 'to-do',
      label: 'To do',
      match: (c) => mine(c) && (WAITING.includes(c.status) || IN_HAND.includes(c.status)),
      sort: byNextJob,
      note: (rows) => {
        const waiting = rows.filter((c) => WAITING.includes(c.status)).length
        return waiting ? (
          <TreePill icon="bell" value={waiting} label="Waiting for your answer" />
        ) : null
      },
      emptyText: 'Nothing to do.',
    },
    {
      value: 'done',
      label: 'Done',
      match: (c) => mine(c) && c.status === 'completed',
      emptyText: 'Nothing waits for a check.',
    },
    {
      value: 'closed',
      label: 'Closed',
      match: (c) => mine(c) && c.status === 'closed',
      emptyText: 'No closed jobs yet.',
    },
  ] as const satisfies readonly [CaseTab, ...CaseTab[]]

  const mineNow = cases.data?.filter((c) => mine(c)) ?? []
  const waiting = mineNow.filter((c) => WAITING.includes(c.status)).length
  const overdue = mineNow.filter((c) => IN_HAND.includes(c.status) && isOverdue(c)).length

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="My work orders"
        description={
          cases.data && (
            <PillRow>
              <TreePill icon="bell" value={waiting} label="New jobs waiting for your answer" />
              {overdue > 0 && <AlertPill icon="clock" value={overdue} label="Overdue" />}
            </PillRow>
          )
        }
      />
      {/* Meeting 07/11: the technician sees when each job is planned to start. */}
      <CaseListCard tabs={tabs} variant="cards" showRequester timeColumn="planned" />
    </div>
  )
}
