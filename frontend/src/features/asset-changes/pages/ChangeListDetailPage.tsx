import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { BackLink } from '@/app/BackLink'
import { useAuth } from '@/features/auth'
import { TreePill, useFacilityTree } from '@/features/facilities'
import { FloorPlanImage } from '@/features/facilities/components/FloorPlan'
import { assetChangeEditPath, assetDetailPath, paths } from '@/app/paths'
import {
  Alert,
  Badge,
  Button,
  ConfirmDialog,
  Dialog,
  DialogActions,
  ErrorBlock,
  Icon,
  type IconName,
  LinkButton,
  LoadingBlock,
  PageHeader,
  Tabs,
  TextArea,
} from '@/shared/ui'
import { formatDate, formatDateTime } from '@/shared/utils/format'
import { assetChangesApi } from '../api'
import { ChangeListStatusBadge } from '../components/ChangeListStatusBadge'
import { ChangeTree } from '../components/ChangeTree'
import { useChangeList, useChangeMutation } from '../hooks'
import { rejectChangeListSchema, type RejectChangeListValues } from '../schemas'
import { namesInShort } from '../tree'
import {
  CHANGE_KIND_LABELS,
  ROOM_KIND_LABELS,
  type ChangeItem,
  type ChangeListDetail,
} from '../types'

/**
 * One change list: the building tree with its changes marked (the manager reviews it the way the staff wrote it,
 * meeting note 18/11), and the list of its lines with why a line cannot be applied now.
 */
export function ChangeListDetailPage() {
  const id = Number(useParams().id)
  const list = useChangeList(id)
  if (list.isPending) return <LoadingBlock rows={5} />
  if (list.error)
    return (
      <ErrorBlock
        what="the setup request"
        message={list.error.message}
        onRetry={() => void list.refetch()}
      />
    )
  return <ListView l={list.data} />
}

type Confirm = 'submit' | 'withdraw' | 'approve' | 'delete'

const CONFIRMS: Record<Confirm, { title: string; text: string; label: string }> = {
  submit: {
    title: 'Send for approval',
    text: 'The managers are told. Locked unless a manager rejects it.',
    label: 'Send',
  },
  withdraw: {
    title: 'Take back setup request',
    text: 'Back to Draft; the managers are told.',
    label: 'Take back',
  },
  approve: {
    title: 'Approve setup request',
    text: 'All changes are made now, or none.',
    label: 'Approve',
  },
  delete: {
    title: 'Delete setup request',
    text: 'Nothing in the building changes.',
    label: 'Delete',
  },
}

function ListView({ l }: { l: ChangeListDetail }) {
  const navigate = useNavigate()
  const tree = useFacilityTree()
  const [view, setView] = useState<'tree' | 'lines'>('tree')
  const [confirm, setConfirm] = useState<Confirm | null>(null)
  const [rejecting, setRejecting] = useState(false)
  // The version read when a dialog opened: the page may refresh behind it, the answer is about what was read.
  const [seen, setSeen] = useState(l.version)
  const { user } = useAuth()
  const isStaff = user?.role === 'staff'
  const mine = l.staff.id === user?.id
  const submit = useChangeMutation(assetChangesApi.submit)
  const withdraw = useChangeMutation(assetChangesApi.withdraw)
  const approve = useChangeMutation(assetChangesApi.approve)
  const remove = useChangeMutation(assetChangesApi.remove, { deletes: true })
  const mutations = { submit, withdraw, approve, delete: remove }
  const running = confirm === null ? remove : mutations[confirm]
  const can = (a: ChangeListDetail['allowedActions'][number]) => l.allowedActions.includes(a)
  const open = (c: Confirm) => {
    mutations[c].reset()
    setSeen(l.version)
    setConfirm(c)
  }
  const problems = l.items.filter((i) => i.problem !== null).length

  return (
    <div className="flex max-w-[1040px] flex-col gap-5">
      <PageHeader
        above={<BackLink to={paths.assetChanges} label="Setup requests" />}
        title={l.title}
        description={
          <span className="flex flex-wrap items-center gap-1.5">
            <span className="text-ink font-mono text-xs">{l.code}</span>
            <ChangeListStatusBadge status={l.status} />
            <TreePill icon="building" value={l.buildingNames.join(', ') || '—'} label="Buildings" />
            <TreePill icon="swap" value={l.itemCount} label="Changes" />
            <TreePill icon="users" value={l.staff.fullName} label="Staff" />
          </span>
        }
        actions={
          <>
            {can('delete') && (
              <Button variant="danger" onClick={() => open('delete')}>
                Delete
              </Button>
            )}
            {can('reject') && (
              <Button variant="secondary" onClick={() => (setSeen(l.version), setRejecting(true))}>
                <Icon name="close" /> Reject
              </Button>
            )}
            {can('edit') && (
              <LinkButton variant="secondary" to={assetChangeEditPath(l.id)}>
                <Icon name="compose" /> Edit
              </LinkButton>
            )}
            {can('withdraw') && (
              <Button variant="secondary" onClick={() => open('withdraw')}>
                <Icon name="back" /> Take back
              </Button>
            )}
            {can('submit') && (
              <Button variant="primary" disabled={problems > 0} onClick={() => open('submit')}>
                <Icon name="send" /> Send
              </Button>
            )}
            {can('approve') && (
              <Button variant="primary" disabled={problems > 0} onClick={() => open('approve')}>
                <Icon name="checkCircle" /> Approve
              </Button>
            )}
          </>
        }
      />

      {(l.submittedAt || (l.reviewer && l.reviewedAt)) && (
        <div className="text-muted flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
          {l.submittedAt && (
            <span className="flex items-center gap-1.5" title="Sent">
              <Icon name="send" /> {formatDateTime(l.submittedAt)}
            </span>
          )}
          {l.reviewer && l.reviewedAt && (
            <span
              className="flex items-center gap-1.5"
              title={l.status === 'approved' ? 'Approved by' : 'Rejected by'}
            >
              <Icon name={l.status === 'approved' ? 'checkCircle' : 'close'} />
              {l.reviewer.fullName}, {formatDate(l.reviewedAt)}
            </span>
          )}
        </div>
      )}

      {problems > 0 && (
        <Alert>
          {problems} {problems === 1 ? 'change cannot' : 'changes cannot'} be made now.{' '}
          {can('edit') ? 'Edit to fix.' : 'Reject so the staff fix it.'}
        </Alert>
      )}
      {l.status === 'rejected' && l.rejectReason && (
        <Alert tone="notice">Rejected: {l.rejectReason}</Alert>
      )}
      {l.status === 'draft' && mine && <Alert tone="info">Only you see this draft.</Alert>}
      {isStaff && !mine && l.status !== 'approved' && (
        <Alert tone="notice">
          {l.staff.fullName} no longer looks after this building.{' '}
          {can('withdraw') ? 'Take it back' : 'Edit it'} to take over.
        </Alert>
      )}
      {l.status === 'pending' && mine && can('withdraw') && (
        <Alert tone="info">No manager for all of these buildings? Take it back and split it.</Alert>
      )}
      {l.note && (
        <p className="flex items-start gap-2 text-sm whitespace-pre-line">
          <Icon name="chat" className="text-muted mt-0.5" />
          <span className="sr-only">Note:</span>
          {l.note}
        </p>
      )}

      <Tabs
        items={[
          { value: 'tree', label: 'Tree' },
          { value: 'lines', label: 'Changes', count: l.items.length },
        ]}
        value={view}
        onChange={setView}
      />
      {view === 'tree' ? (
        tree.data ? (
          // read only; after approval the changes are in the tree itself
          <ChangeTree
            tree={tree.data}
            lines={l.status === 'approved' ? [] : l.items}
            types={[]}
            makers={[]}
          />
        ) : (
          <LoadingBlock rows={4} />
        )
      ) : (
        <ol className="border-border bg-surface rounded-card flex flex-col border">
          {reviewRows(l.items).map((row) =>
            Array.isArray(row) ? (
              <GroupRow key={row[0]!.id} group={row} items={l.items} />
            ) : (
              <ItemRow key={row.id} item={row} items={l.items} approved={l.status === 'approved'} />
            ),
          )}
        </ol>
      )}

      {confirm && (
        <ConfirmDialog
          open
          onClose={() => setConfirm(null)}
          title={CONFIRMS[confirm].title}
          description={CONFIRMS[confirm].text}
          confirmLabel={CONFIRMS[confirm].label}
          loading={running.isPending}
          error={running.error?.message}
          onConfirm={() =>
            confirm === 'delete'
              ? remove.mutate(
                  { id: l.id },
                  { onSuccess: () => void navigate(paths.assetChanges, { replace: true }) },
                )
              : running.mutate({ id: l.id, version: seen }, { onSuccess: () => setConfirm(null) })
          }
        />
      )}
      {rejecting && (
        <Dialog
          open
          onClose={() => setRejecting(false)}
          title="Reject setup request"
          description="The staff fix it and send it again."
        >
          <RejectForm listId={l.id} version={seen} onDone={() => setRejecting(false)} />
        </Dialog>
      )}
    </div>
  )
}

/**
 * Team note 23/12: a whole building is hundreds of lines. New floors of one building and new plain rooms of one floor
 * become one row, so the manager reads what was made by hand.
 */
function reviewRows(items: ChangeItem[]): (ChangeItem | ChangeItem[])[] {
  const groupOf = (i: ChangeItem) =>
    !i.problem &&
    !i.photo &&
    (i.kind === 'add_floor' ||
      (i.kind === 'add_room' && i.roomKind !== 'common' && i.roomKind !== 'technical'))
      ? `${i.kind}/${i.buildingId ?? i.floorId ?? i.parentKey}`
      : null
  const groups = new Map<string, ChangeItem[]>()
  const rows: (ChangeItem | ChangeItem[])[] = []
  for (const i of items) {
    const key = groupOf(i)
    const group = key && groups.get(key)
    if (group) group.push(i)
    else if (key) {
      const started = [i]
      groups.set(key, started)
      rows.push(started)
    } else rows.push(i)
  }
  return rows.map((r) => (Array.isArray(r) && r.length === 1 ? r[0]! : r))
}

/** "12 new rooms, 501, 502, 503 … 512"; a click shows every name. */
function GroupRow({ group, items }: { group: ChangeItem[]; items: ChangeItem[] }) {
  const [open, setOpen] = useState(false)
  const first = group[0]!
  const parent = items.find((o) => o.key === first.parentKey)
  const floors = first.kind === 'add_floor'
  const names = group.map((i) => i.name ?? '')
  const where = parent
    ? `${parent.kind === 'add_floor' ? 'Floor ' : ''}${parent.name}`
    : first.targetLabel
  return (
    <li className="border-rule flex gap-4 border-b px-5 py-3 last:border-0">
      <span className="text-muted w-6 flex-none pt-0.5 text-right text-sm tabular-nums">
        {first.position}.
      </span>
      <button
        type="button"
        aria-expanded={open}
        onClick={() => setOpen(!open)}
        className="flex min-w-0 flex-1 flex-col gap-1 text-left"
      >
        <span className="flex flex-wrap items-center gap-2">
          <Badge tone="positive">{floors ? 'New floors' : 'New rooms'}</Badge>
          <span className="font-medium tabular-nums">{group.length}</span>
          {where && <TreePill icon="pin" value={where} label="Where" />}
        </span>
        <span className="text-muted text-sm tabular-nums">
          {open ? names.join(', ') : namesInShort(names)}
        </span>
      </button>
    </li>
  )
}

/** One line: the kind, what it changes and the new values, then its problem if any. */
function ItemRow({
  item: i,
  items,
  approved,
}: {
  item: ChangeItem
  items: ChangeItem[]
  approved: boolean
}) {
  const parent = i.parentKey ? items.find((o) => o.key === i.parentKey) : undefined
  const isAsset = i.kind === 'add_asset' || i.kind === 'edit_asset'
  // Where a new thing goes: a new place of this list, or the existing one (its label).
  const where = parent
    ? `in the new ${parent.kind === 'add_building' ? 'building' : parent.kind === 'add_floor' ? 'floor' : 'room'} ${parent.name}`
    : i.targetLabel && `in ${i.targetLabel}`
  const what =
    i.kind === 'add_building'
      ? `Building ${i.name}`
      : i.kind === 'add_floor'
        ? `Floor ${i.name}`
        : i.kind === 'add_room'
          ? `Room ${i.name}`
          : i.kind === 'add_asset'
            ? (i.name ?? '')
            : (i.targetLabel ?? 'Deleted since')
  const moved = i.kind === 'edit_asset' && (parent || (i.at && i.roomId !== i.at.roomId))
  const details: { icon: IconName; value: string; label: string }[] = []
  const add = (ok: unknown, icon: IconName, value: string, label: string) => {
    if (ok) details.push({ icon, value, label })
  }
  add(
    (i.kind === 'add_floor' || i.kind === 'add_room' || i.kind === 'add_asset') && where,
    'pin',
    where || '',
    'Where',
  )
  add(
    i.kind === 'edit_building' || (i.kind === 'add_building' && i.address),
    'pin',
    i.address ?? '—',
    'Address',
  )
  add(i.kind === 'edit_building', 'building', i.name ?? '', 'Name')
  add(i.areaM2, 'area', `${i.areaM2?.toLocaleString('en-US')} m²`, 'Area')
  add(
    i.kind === 'add_room' || i.kind === 'rename_room',
    'door',
    ROOM_KIND_LABELS[i.roomKind ?? 'leased'],
    'Kind',
  )
  add(
    (i.kind === 'add_floor' || i.kind === 'rename_floor') && i.photo,
    'layers',
    'Floor plan',
    'Plan',
  )
  add(i.kind === 'rename_floor' || i.kind === 'rename_room', 'compose', i.name ?? '', 'New name')
  add(i.kind === 'edit_asset' && i.name, 'compose', i.name ?? '', 'Name')
  add(moved, 'swap', parent ? (where ?? '') : 'Another room', 'Moves')
  add(isAsset && i.typeName, 'box', i.typeName ?? '', 'Type')
  add(isAsset && (i.quantity ?? 1) > 1, 'layers', `×${i.quantity}`, 'Lot')
  add(isAsset, 'truck', i.manufacturerName ?? '—', 'Maker')
  add(
    isAsset && i.warrantyEndDate,
    'shield',
    i.warrantyEndDate ? formatDate(i.warrantyEndDate) : '',
    'Warranty until',
  )
  add(isAsset && i.hasCopyright, 'key', 'Maker only', 'Copyrighted')

  return (
    <li className="border-rule flex gap-4 border-b px-5 py-3 last:border-0">
      <span className="text-muted w-6 flex-none pt-0.5 text-right text-sm tabular-nums">
        {i.position}.
      </span>
      <div className="flex min-w-0 flex-1 flex-col gap-1">
        <div className="flex flex-wrap items-center gap-2">
          <Badge
            tone={
              i.kind.startsWith('delete') || i.kind === 'retire_asset'
                ? 'negative'
                : i.kind.startsWith('add')
                  ? 'positive'
                  : 'accent'
            }
          >
            {CHANGE_KIND_LABELS[i.kind]}
          </Badge>
          {approved && i.assetId && i.kind !== 'delete_asset' ? (
            <Link
              to={assetDetailPath(i.assetId)}
              className="font-medium underline-offset-2 hover:underline"
            >
              {what}
            </Link>
          ) : (
            <span className="font-medium">{what}</span>
          )}
        </div>
        {details.length > 0 && (
          <div className="flex flex-wrap items-center gap-1.5">
            {details.map((d) => (
              <TreePill key={d.label} icon={d.icon} value={d.value} label={d.label} />
            ))}
          </div>
        )}
        {(i.kind === 'add_floor' || i.kind === 'rename_floor') && i.photoUrl && (
          <div className="max-w-72">
            <FloorPlanImage url={i.photoUrl} floor={`Floor ${i.name}`} />
          </div>
        )}
        {i.problem && <p className="text-negative text-[13px]">{i.problem}</p>}
      </div>
    </li>
  )
}

function RejectForm({
  listId,
  version,
  onDone,
}: {
  listId: number
  version: number
  onDone: () => void
}) {
  const reject = useChangeMutation(assetChangesApi.reject)
  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<RejectChangeListValues>({
    resolver: zodResolver(rejectChangeListSchema),
    defaultValues: { reason: '' },
  })
  return (
    <form
      onSubmit={handleSubmit((v) =>
        reject.mutate({ id: listId, version, ...v }, { onSuccess: onDone }),
      )}
      noValidate
      className="flex flex-col gap-4"
    >
      <TextArea
        label="Reason *"
        placeholder="e.g. Room 503 is 5-03 on the plans."
        rows={3}
        error={errors.reason?.message}
        {...register('reason')}
      />
      {reject.error && <Alert>{reject.error.message}</Alert>}
      <DialogActions>
        <Button variant="ghost" onClick={onDone}>
          Back
        </Button>
        <Button type="submit" variant="danger" loading={reject.isPending}>
          Reject
        </Button>
      </DialogActions>
    </form>
  )
}
