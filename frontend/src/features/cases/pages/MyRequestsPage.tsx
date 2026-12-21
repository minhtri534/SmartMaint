import { paths } from '@/app/paths'
import { LinkButton, PageHeader } from '@/shared/ui'
import { TreePill } from '@/features/facilities/components/TreeLook'
import { CaseListCard, type CaseTab } from '../components/CaseListCard'
import { PillRow } from '../components/CaseLook'
import { useCases } from '../hooks'
import { FINAL_STATUSES, type CaseSummary } from '../types'

const isOpen = (c: CaseSummary) => !FINAL_STATUSES.includes(c.status)

const TABS = [
  { value: 'open', label: 'Open', match: isOpen, emptyText: 'No open requests.' },
  {
    value: 'finished',
    label: 'Finished',
    match: (c) => !isOpen(c),
    emptyText: 'No finished requests yet.',
  },
  {
    value: 'all',
    label: 'All',
    match: () => true,
    emptyText: 'Nothing reported yet.',
  },
] as const satisfies readonly [CaseTab, ...CaseTab[]]

/** EMP-03 My requests (customer). Question: "What is happening with what I reported?" */
export function MyRequestsPage() {
  const cases = useCases()
  const open = cases.data?.filter(isOpen) ?? []
  const inWork = open.filter((c) => c.technician).length

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="My requests"
        description={
          cases.data && (
            <PillRow>
              <TreePill icon="requests" value={open.length} label="Open" />
              <TreePill icon="wrench" value={inWork} label="With a technician" />
            </PillRow>
          )
        }
        actions={
          <LinkButton to={paths.newRequest} variant="primary">
            New request
          </LinkButton>
        }
      />
      <CaseListCard tabs={TABS} showTechnician />
    </div>
  )
}
