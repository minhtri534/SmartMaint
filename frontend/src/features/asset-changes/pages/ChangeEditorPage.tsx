import { useEffect, useRef, useState } from 'react'
import { Navigate, useBlocker, useNavigate, useParams } from 'react-router'
import { assetChangeDetailPath, paths } from '@/app/paths'
import { useAuth } from '@/features/auth'
import { TreeDot, TreePill, useFacilityTree } from '@/features/facilities'
import {
  Alert,
  Button,
  Card,
  CardHeader,
  ConfirmDialog,
  ErrorBlock,
  Icon,
  LinkButton,
  LoadingBlock,
  PageHeader,
} from '@/shared/ui'
import { formatDate } from '@/shared/utils/format'
import { toApiError } from '@/lib/api-error'
import { assetChangesApi } from '../api'
import { ChangeTree } from '../components/ChangeTree'
import {
  useAssetTypeOptions,
  useChangeList,
  useChangeLists,
  useChangeMutation,
  useManufacturerOptions,
} from '../hooks'
import { toRequest, withoutLine, type Line } from '../tree'
import { CHANGE_KIND_LABELS } from '../types'
import type { ChangeListDetail } from '../types'

/**
 * Staff (meeting note 18/11, tree version 24/11): edit buildings, floors, rooms and assets on the tree. Every edit is a
 * line of the staff member's draft, saved right after it; nothing changes in the building until a manager approves the
 * list. /asset-changes/draft opens the newest draft (or starts one at the first edit); /asset-changes/:id/edit opens a
 * draft or a rejected list.
 */
export function ChangeEditorPage() {
  const id = Number(useParams().id) || null
  return <EditorPage key={id ?? 'draft'} routeId={id} />
}

function EditorPage({ routeId }: { routeId: number | null }) {
  const navigate = useNavigate()
  const { user } = useAuth()
  const lists = useChangeLists()
  // What the editor opens with, decided once (null = a new draft): the lists refresh while it is open, also with the
  // draft it has just made itself, and that must not restart it.
  const [start, setStart] = useState<number | null | undefined>(routeId ?? undefined)
  if (start === undefined && lists.data && !lists.isFetching) {
    const drafts = lists.data
      // Not a draft to take over: that one opens from its own page.
      .filter((l) => l.status === 'draft' && l.staff.id === user?.id)
      .sort((x, y) => y.updatedAt.localeCompare(x.updatedAt))
    setStart(drafts[0]?.id ?? null)
  }
  const [createdId, setCreatedId] = useState<number | null>(null)
  const list = useChangeList(start ?? createdId)
  // Reload after someone else changed the list: the editor starts again from what is saved.
  const [reloads, setReloads] = useState(0)
  const tree = useFacilityTree()
  const types = useAssetTypeOptions()
  const makers = useManufacturerOptions()

  const reload = async () => {
    const fresh = await list.refetch()
    if (fresh.isSuccess) {
      setStart(fresh.data.id)
      setReloads((n) => n + 1)
    } else if (toApiError(fresh.error).status === 404) {
      void navigate(paths.assetChanges)
    }
  }

  // Only a first load that failed: a failed refresh behind the editor keeps the lines not saved yet.
  const failed = [lists, list, tree, types, makers].find((q) => q.isLoadingError)
  if (failed && !(start === null && failed === list))
    return (
      <ErrorBlock
        what="the building tree"
        message={failed.error?.message}
        onRetry={() => void failed.refetch()}
      />
    )
  if (
    start === undefined ||
    (start !== null && !list.data) ||
    !tree.data ||
    !types.data ||
    !makers.data
  )
    return <LoadingBlock rows={6} />
  // A sent or approved list is no longer edited here.
  if (list.data && !list.data.allowedActions.includes('edit'))
    return <Navigate to={assetChangeDetailPath(list.data.id)} replace />
  return (
    <Editor
      key={reloads}
      list={list.data ?? null}
      tree={tree.data}
      types={types.data}
      makers={makers.data}
      onCreated={setCreatedId}
      onReload={() => void reload()}
    />
  )
}

/**
 * message: why the last save failed, kept while it is tried again. retry: the network or the server failed, so the
 * same request may work later. reload: someone else changed the list.
 */
type SaveState = {
  status: 'saved' | 'saving' | 'error'
  message?: string
  retry?: boolean
  reload?: boolean
}
const RETRY_MS = 5_000
/** How long a link waits for a running save before it asks. */
const LEAVE_WAIT_MS = 3_000

/** What the server fills in or renews at each save: no part of what the staff member wrote. */
const FILLED_IN = ['id', 'position', 'typeName', 'manufacturerName', 'photo', 'targetUpdatedAt']

/** Is the stored list the one this page sent? Then the save worked and only its answer was lost. */
function sameLines(stored: Line[], sent: Line[]): boolean {
  const isEmpty = (v: unknown) => v == null || v === '' || (Array.isArray(v) && v.length === 0)
  const written = (l: Line) =>
    JSON.stringify(
      Object.entries(toRequest(l))
        .filter(([field, value]) => !FILLED_IN.includes(field) && !isEmpty(value))
        .sort(([x], [y]) => x.localeCompare(y)),
    )
  const byKey = new Map(stored.map((l) => [l.key, written(l)]))
  return stored.length === sent.length && sent.every((l) => byKey.get(l.key) === written(l))
}

/** What to show for a failed save; a refused field names its line ("items[3].warrantyEndDate"). */
function saveError(error: unknown, sent: Line[]): SaveState {
  const e = toApiError(error)
  const refused = Object.entries(e.fieldErrors).map(([field, messages]) => {
    const line = sent[Number(/^items\[(\d+)\]/i.exec(field)?.[1] ?? -1)]
    const what = line && `${CHANGE_KIND_LABELS[line.kind]} ${line.name ?? line.targetLabel ?? ''}`
    return `${what ? `${what.trim()}: ` : ''}${messages.join(' ')}`
  })
  return {
    status: 'error',
    message: refused.length > 0 ? refused.join(' ') : e.message,
    retry: e.status === 0 || e.status >= 500,
    reload: e.status === 409 || e.status === 404,
  }
}

const saving = (before: SaveState): SaveState => ({ status: 'saving', message: before.message })

function Editor({
  list,
  tree,
  types,
  makers,
  onCreated,
  onReload,
}: {
  list: ChangeListDetail | null
  tree: NonNullable<ReturnType<typeof useFacilityTree>['data']>
  types: NonNullable<ReturnType<typeof useAssetTypeOptions>['data']>
  makers: NonNullable<ReturnType<typeof useManufacturerOptions>['data']>
  onCreated: (id: number) => void
  onReload: () => void
}) {
  const navigate = useNavigate()
  const [lines, setLines] = useState<Line[]>(list?.items ?? [])
  const [save, setSave] = useState<SaveState>({ status: 'saved' })
  const [discarding, setDiscarding] = useState(false)
  const saver = useChangeMutation(async (request: Parameters<typeof assetChangesApi.save>[0]) => {
    const saved = await assetChangesApi.save(request)
    // Before the lists refresh, so the page knows the new draft is the one open here.
    if (request.id === null) onCreated(saved.id)
    return saved
  })
  const discarded = useRef(false)
  const remove = useChangeMutation(
    async (target: { id: number }) => {
      await assetChangesApi.remove(target)
      // Before the lists refresh: they no longer have this draft, so the page would ask for it in vain.
      discarded.current = true
      await navigate(paths.assetChanges, { replace: true })
    },
    { deletes: true },
  )

  // One save at a time: the first one creates the draft, the next ones must use its id.
  const listId = useRef<number | null>(list?.id ?? null)
  const listVersion = useRef<number | null>(list?.version ?? null)
  const latest = useRef(lines)
  const busy = useRef(false)
  // An edit not sent yet (or whose save failed).
  const dirty = useRef(false)
  // The lines of a save that got no answer: the server may have stored them all the same.
  const unanswered = useRef<Line[] | null>(null)
  const title = useRef(list?.title ?? `Changes of ${formatDate(new Date().toISOString())}`)
  const [code, setCode] = useState(list?.code ?? null)
  const [savedId, setSavedId] = useState(list?.id ?? null)

  const send = async (sent: Line[]) => {
    const put = () =>
      saver.mutateAsync({
        id: listId.current,
        title: title.current,
        note: list?.note ?? null,
        items: sent.map(toRequest),
        version: listVersion.current,
      })
    try {
      return await put()
    } catch (e) {
      if (toApiError(e).status !== 409 || listId.current === null) throw e
      // Perhaps nobody else changed it: a save of this page was stored but its answer got lost (the browser itself also
      // sends a request again when the connection breaks).
      const stored = await assetChangesApi.get(listId.current)
      const own = [sent, unanswered.current].some((l) => l && sameLines(stored.items, l))
      if (!own) throw e
      listVersion.current = stored.version
      return await put()
    }
  }

  const flush = async () => {
    // A running save sends the newest lines before it ends.
    if (busy.current || !dirty.current) return
    busy.current = true
    setSave(saving)
    let sent = latest.current
    try {
      do {
        dirty.current = false
        sent = latest.current
        const saved = await send(sent)
        unanswered.current = null
        listId.current = saved.id
        listVersion.current = saved.version
        setSavedId(saved.id)
        setCode(saved.code)
        // What the server found about each line (its problem, where its target is) joins the lines kept here.
        const byKey = new Map(saved.items.map((i) => [i.key, i]))
        const sentLine = new Map(sent.map((l) => [l.key, l]))
        // A new photo (data URL) is stored once: later saves send the stored path, not the image again.
        // The time of its target goes back with every save (not to a line undone and made again meanwhile).
        const withSaved = (l: Line): Line => {
          const s = byKey.get(l.key)
          const was = sentLine.get(l.key)
          if (!s || !was) return l
          const photoSaved = !!l.photo?.startsWith('data:') && was.photo === l.photo
          return {
            ...l,
            ...(photoSaved && { photo: s.photo, photoUrl: s.photoUrl ?? null }),
            ...(!l.targetUpdatedAt &&
              !was.targetUpdatedAt &&
              was.kind === l.kind && { targetUpdatedAt: s.targetUpdatedAt }),
          }
        }
        latest.current = latest.current.map(withSaved)
        setLines((current) =>
          current.map((l) => {
            const s = byKey.get(l.key)
            return s ? { ...withSaved(l), problem: s.problem, at: s.at } : l
          }),
        )
      } while (dirty.current)
      setSave({ status: 'saved' })
    } catch (e) {
      const failed = saveError(e, sent)
      dirty.current = true
      if (failed.retry) unanswered.current ??= sent
      // The first save makes the draft: repeating it by itself could make a second one, so that is the user's Retry.
      setSave({ ...failed, retry: failed.retry && listId.current !== null })
    } finally {
      busy.current = false
    }
  }

  // Saved shortly after each edit (several quick edits make one save).
  const [version, setVersion] = useState(0)
  useEffect(() => {
    if (version === 0) return
    const timer = setTimeout(() => void flush(), 350)
    return () => clearTimeout(timer)
    // flush reads refs only
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [version])

  // The network or the server failed: try again until it works.
  useEffect(() => {
    if (save.status !== 'error' || !save.retry) return
    const timer = setTimeout(() => void flush(), RETRY_MS)
    return () => clearTimeout(timer)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [save])

  // Leaving with unsaved changes: the browser asks when the tab closes; inside the app a running save is waited for,
  // a failed one asks.
  const unsaved = save.status !== 'saved'
  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) =>
      unsaved && !discarded.current && currentLocation.pathname !== nextLocation.pathname,
  )
  useEffect(() => {
    if (!unsaved) return
    const ask = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener('beforeunload', ask)
    return () => window.removeEventListener('beforeunload', ask)
  }, [unsaved])
  useEffect(() => {
    if (blocker.state === 'blocked' && !unsaved) void blocker.proceed()
  }, [blocker, unsaved])
  // A save that takes long (or waits for the network) asks too, instead of a link that does nothing.
  const [waited, setWaited] = useState(false)
  useEffect(() => {
    if (blocker.state !== 'blocked') return
    const timer = setTimeout(() => setWaited(true), LEAVE_WAIT_MS)
    return () => {
      clearTimeout(timer)
      setWaited(false)
    }
  }, [blocker.state])

  const change = (next: Line[]) => {
    latest.current = next
    dirty.current = true
    setSave(saving) // from the edit on, so leaving within the short wait is caught too
    setLines(next)
    setVersion((v) => v + 1)
  }

  const problems = lines.filter((l) => l.problem).length
  const status =
    save.status === 'saving'
      ? save.message
        ? 'Not saved, trying again…'
        : 'Saving…'
      : save.status === 'error'
        ? 'Not saved'
        : savedId
          ? 'Saved'
          : 'Nothing changed yet'

  return (
    <div className="flex max-w-[1040px] flex-col gap-5">
      <PageHeader
        above={
          <LinkButton variant="ghost" to={paths.assetChanges} className="-ml-3">
            Setup requests
          </LinkButton>
        }
        title="Edit setup"
        description={
          <span className="flex flex-wrap items-center gap-1.5">
            {code && <span className="text-ink font-mono text-xs">{code}</span>}
            <TreePill icon="swap" value={lines.length} label="Changes" />
            <span className="flex items-center gap-1.5 text-xs">
              <TreeDot
                tone={save.message ? 'alert' : save.status === 'saving' ? 'change' : 'ok'}
                label={status}
              />
              {status}
            </span>
          </span>
        }
        actions={
          <>
            {savedId && (
              <Button variant="danger" onClick={() => (remove.reset(), setDiscarding(true))}>
                <Icon name="close" /> Discard
              </Button>
            )}
            <Button
              variant="primary"
              disabled={lines.length === 0 || save.status !== 'saved' || !savedId}
              onClick={() => void navigate(assetChangeDetailPath(savedId!))}
            >
              <Icon name="send" /> Review and send
            </Button>
          </>
        }
      />

      {list?.status === 'rejected' && list.rejectReason && (
        <Alert tone="notice">Rejected: {list.rejectReason}</Alert>
      )}
      {save.message && (
        <Alert>
          <span className="flex flex-wrap items-center justify-between gap-2">
            {save.message}
            {save.reload ? (
              <Button onClick={onReload}>Reload</Button>
            ) : (
              <Button loading={save.status === 'saving'} onClick={() => void flush()}>
                Retry
              </Button>
            )}
          </span>
        </Alert>
      )}
      {problems > 0 && (
        <Alert tone="notice">
          {problems} {problems === 1 ? 'change cannot' : 'changes cannot'} be made now: see the red
          notes.
        </Alert>
      )}

      <ChangeTree tree={tree} lines={lines} onChange={change} types={types} makers={makers} />

      {/* Every line that cannot be made, also one the tree cannot show (its place is gone). */}
      {problems > 0 && (
        <Card>
          <CardHeader
            title="Cannot be made"
            aside={<TreePill icon="info" value={problems} label="Changes that cannot be made" />}
          />
          <ul className="flex flex-col text-sm">
            {lines
              .filter((l) => l.problem)
              .map((l) => (
                <li
                  key={l.key}
                  className="border-rule flex items-start justify-between gap-3 border-b py-2.5 first:pt-0 last:border-0"
                >
                  <div className="min-w-0">
                    <span className="font-medium">{CHANGE_KIND_LABELS[l.kind]}</span>{' '}
                    {l.name ?? l.targetLabel ?? ''}
                    <p className="text-negative text-[13px]">{l.problem}</p>
                  </div>
                  <Button
                    variant="ghost"
                    aria-label={`Remove ${CHANGE_KIND_LABELS[l.kind]} ${l.name ?? l.targetLabel ?? ''}`}
                    title="Remove"
                    className="text-muted! hover:text-negative! w-8 px-0"
                    onClick={() => change(withoutLine(lines, l.key))}
                  >
                    <Icon name="close" />
                  </Button>
                </li>
              ))}
          </ul>
        </Card>
      )}

      {discarding && savedId && (
        <ConfirmDialog
          open
          onClose={() => setDiscarding(false)}
          title="Discard draft"
          description="All its changes are dropped."
          confirmLabel="Discard"
          loading={remove.isPending}
          error={remove.error?.message}
          onConfirm={() => remove.mutate({ id: savedId })}
        />
      )}
      {blocker.state === 'blocked' && (save.message || waited) && (
        <ConfirmDialog
          open
          onClose={() => blocker.reset()}
          title="Leave without saving?"
          description="Your last changes are not saved."
          confirmLabel="Leave"
          onConfirm={() => void blocker.proceed()}
        />
      )}
    </div>
  )
}
