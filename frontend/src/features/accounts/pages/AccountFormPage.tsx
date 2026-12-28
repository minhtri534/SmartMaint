import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import {
  useController,
  useForm,
  useWatch,
  type Control,
  type UseFormRegister,
} from 'react-hook-form'
import { useNavigate, useParams } from 'react-router'
import { accountDetailPath, paths } from '@/app/paths'
import { ROLE_LABELS, ROLES } from '@/shared/types/role'
import { cn } from '@/shared/utils/cn'
import {
  Alert,
  Badge,
  Button,
  ErrorBlock,
  FormActions,
  FormSection,
  Icon,
  LinkButton,
  LoadingBlock,
  PageHeader,
  SearchInput,
  Segmented,
  Select,
  TextField,
} from '@/shared/ui'
import { applyFieldErrors } from '@/shared/utils/apply-field-errors'
import { accountsApi } from '../api'
import { TemporaryPasswordDialog } from '../components/TemporaryPasswordDialog'
import {
  useAccount,
  useAccountMutation,
  useBuildingOptions,
  useBuildingStaff,
  useSpecialties,
} from '../hooks'
import {
  accountSchema,
  blank,
  emptyAccountForm,
  toRoleDetails,
  type AccountFormValues,
} from '../schemas'
import type { AccountDetail, BuildingOption, BuildingStaff, SpecialtyRef } from '../types'

type Mode = 'create' | 'edit'

/**
 * ADM-03 Create / Edit user.
 * The role decides the extra fields: technician -> rate + specialties, staff -> buildings (+ primary),
 * manager -> buildings.
 */
export function AccountFormPage({ mode }: { mode: Mode }) {
  const { id } = useParams()
  const needsAccount = mode !== 'create'
  const account = useAccount(Number(id), needsAccount)
  const buildings = useBuildingOptions()
  const buildingStaff = useBuildingStaff()
  const specialties = useSpecialties()

  if (
    (needsAccount && account.isPending) ||
    buildings.isPending ||
    buildingStaff.isPending ||
    specialties.isPending
  )
    return <LoadingBlock rows={6} />
  const error =
    (needsAccount ? account.error : null) ??
    buildings.error ??
    buildingStaff.error ??
    specialties.error
  if (error) {
    return (
      <ErrorBlock
        what="the form"
        message={error.message}
        onRetry={() =>
          void Promise.all([
            account.refetch(),
            buildings.refetch(),
            buildingStaff.refetch(),
            specialties.refetch(),
          ])
        }
      />
    )
  }

  return (
    <AccountForm
      mode={mode}
      account={needsAccount ? account.data! : null}
      buildings={buildings.data!}
      buildingStaff={buildingStaff.data!}
      specialties={specialties.data!}
    />
  )
}

function toFormValues(a: AccountDetail | null): AccountFormValues {
  if (!a) return emptyAccountForm
  return {
    fullName: a.fullName,
    email: a.email ?? '',
    phoneNumber: a.phoneNumber ?? '',
    role: a.role,
    hourlyRate: a.hourlyRate !== null ? String(a.hourlyRate) : '',
    specialtyIds: a.specialties.map((s) => String(s.id)),
    buildingIds: a.buildings.map((b) => String(b.buildingId)),
    primaryBuildingIds: a.buildings.filter((b) => b.isPrimary).map((b) => String(b.buildingId)),
  }
}

const TITLES: Record<Mode, string> = {
  create: 'New account',
  edit: 'Edit account',
}

function AccountForm({
  mode,
  account,
  buildings,
  buildingStaff,
  specialties,
}: {
  mode: Mode
  account: AccountDetail | null
  buildings: BuildingOption[]
  buildingStaff: BuildingStaff[]
  specialties: SpecialtyRef[]
}) {
  const navigate = useNavigate()
  const [created, setCreated] = useState<{
    id: number
    name: string
    email: string | null
    password: string | null
  } | null>(null)
  const create = useAccountMutation(accountsApi.create)
  const update = useAccountMutation(accountsApi.update)
  const mutation = mode === 'create' ? create : update

  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors },
  } = useForm<AccountFormValues>({
    resolver: zodResolver(accountSchema),
    defaultValues: toFormValues(account),
  })
  const role = useWatch({ control, name: 'role' })

  const onSubmit = handleSubmit((v) => {
    const details = toRoleDetails(v)
    const onError = (e: Parameters<typeof applyFieldErrors>[0]) => applyFieldErrors(e, setError)
    if (mode === 'create') {
      create.mutate(
        {
          ...details,
          fullName: v.fullName,
          email: blank(v.email),
          phoneNumber: blank(v.phoneNumber),
          role: v.role,
        },
        {
          onSuccess: (r) =>
            setCreated({
              id: r.account.id,
              name: r.account.fullName,
              email: r.account.email,
              password: r.temporaryPassword,
            }),
          onError,
        },
      )
    } else {
      update.mutate(
        {
          ...details,
          id: account!.id,
          fullName: v.fullName,
          email: blank(v.email),
          phoneNumber: blank(v.phoneNumber),
        },
        { onSuccess: (r) => navigate(accountDetailPath(r.id)), onError },
      )
    }
  })

  const showError = mutation.error && Object.keys(mutation.error.fieldErrors).length === 0

  return (
    <div className="flex max-w-[1040px] flex-col gap-5">
      <PageHeader
        title={TITLES[mode]}
        description={
          mode === 'edit' ? `${account!.fullName} · ${ROLE_LABELS[account!.role]}` : undefined
        }
      />

      <form onSubmit={onSubmit} noValidate className="flex flex-col gap-6">
        <FormSection title="Account">
          <div className="grid gap-4 sm:grid-cols-2">
            <TextField
              label="Full name"
              error={errors.fullName?.message}
              {...register('fullName')}
            />
            <TextField
              label="E-mail"
              type="email"
              hint={mode === 'create' ? 'Signs in; gets the temporary password' : 'Signs in'}
              error={errors.email?.message}
              {...register('email')}
            />
            <TextField
              label="Phone"
              type="tel"
              hint="Optional"
              error={errors.phoneNumber?.message}
              {...register('phoneNumber')}
            />
            {mode === 'edit' ? (
              // Not registered: the role of an account never changes.
              <TextField label="Role" readOnly value={ROLE_LABELS[account!.role]} />
            ) : (
              <Select label="Role" error={errors.role?.message} {...register('role')}>
                {ROLES.map((r) => (
                  <option key={r} value={r}>
                    {ROLE_LABELS[r]}
                  </option>
                ))}
              </Select>
            )}
          </div>
        </FormSection>

        <RoleDetailsCard
          role={role}
          register={register}
          control={control}
          errors={errors}
          buildings={buildings}
          buildingStaff={buildingStaff}
          accountId={account?.id ?? null}
          active={account?.status !== 'deactivated'}
          specialties={[
            ...specialties,
            ...(account?.specialties.filter((s) => !specialties.some((o) => o.id === s.id)) ?? []),
          ]}
        />

        <FormActions error={showError && <Alert>{mutation.error.message}</Alert>}>
          <LinkButton variant="ghost" to={account ? accountDetailPath(account.id) : paths.accounts}>
            Cancel
          </LinkButton>
          <Button type="submit" variant="primary" loading={mutation.isPending}>
            {mode === 'create' ? 'Create account' : 'Save changes'}
          </Button>
        </FormActions>
      </form>

      {created && (
        <TemporaryPasswordDialog
          name={created.name}
          email={created.email}
          password={created.password}
          onClose={() => navigate(accountDetailPath(created.id), { replace: true })}
        />
      )}
    </div>
  )
}

interface RoleDetailsProps {
  role: AccountFormValues['role']
  register: UseFormRegister<AccountFormValues>
  control: ReturnType<typeof useForm<AccountFormValues>>['control']
  errors: ReturnType<typeof useForm<AccountFormValues>>['formState']['errors']
  buildings: BuildingOption[]
  buildingStaff: BuildingStaff[]
  accountId: number | null
  /** A deactivated account takes no building: the API refuses it. */
  active: boolean
  specialties: SpecialtyRef[]
}

/** The fields that only one role has. Admin has none. */
function RoleDetailsCard({
  role,
  register,
  control,
  errors,
  buildings,
  buildingStaff,
  accountId,
  active,
  specialties,
}: RoleDetailsProps) {
  const { field: buildingField } = useController({ control, name: 'buildingIds' })
  const chosenBuildings = buildingField.value
  const [search, setSearch] = useState('')
  const { field: primaryField } = useController({ control, name: 'primaryBuildingIds' })

  if (role === 'admin' || role === 'customer') return null

  if (role === 'technician') {
    return (
      <FormSection title="Technician">
        <div className="flex flex-col gap-4">
          <TextField
            label="Hourly rate (VND)"
            inputMode="decimal"
            hint="Optional"
            className="max-w-60"
            error={errors.hourlyRate?.message}
            {...register('hourlyRate')}
          />
          <SpecialtyPicker control={control} specialties={specialties} />
        </div>
      </FormSection>
    )
  }

  if (!active) {
    return (
      <FormSection title="Buildings">
        <p className="text-muted text-sm">Reactivate the account first.</p>
      </FormSection>
    )
  }

  // staff and manager: the buildings they look after. For staff the ones without a primary come first (team note 23/12):
  // nobody can report a problem there yet.
  const missing = (id: number) =>
    role === 'staff' && !buildingStaff.find((x) => x.buildingId === id)?.primary
  // Leader 25/12: a staff member is the primary of one building only.
  const primaryId = chosenBuildings.find((x) => primaryField.value.includes(x))
  const primaryName = buildings.find((b) => String(b.id) === primaryId)?.name
  const words = search.trim().toLowerCase()
  const shown = buildings
    .filter((b) => !words || b.name.toLowerCase().includes(words))
    .sort((x, y) => Number(missing(y.id)) - Number(missing(x.id)) || x.name.localeCompare(y.name))
  return (
    <FormSection
      title="Buildings"
      aside={role === 'staff' ? '1 primary + 1 backup each' : undefined}
    >
      <div className="mb-3">
        <SearchInput
          label="Search buildings"
          placeholder="Search buildings"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
      </div>
      {shown.length === 0 && <p className="text-muted text-sm">Nothing matches.</p>}
      <ul className="flex max-h-105 flex-col overflow-y-auto">
        {shown.map((b) => {
          const id = String(b.id)
          const chosen = chosenBuildings.includes(id)
          const staff = buildingStaff.find((x) => x.buildingId === b.id)
          const elsewhere = role === 'staff' && primaryId !== undefined && primaryId !== id
          // Neither place is possible: the primary is somewhere else, and a backup needs a primary first.
          const closed = !chosen && elsewhere && missing(b.id)
          return (
            <li
              key={b.id}
              className="border-rule flex flex-wrap items-center justify-between gap-x-3 gap-y-1 border-b py-2.5 last:border-0"
            >
              <label
                className={cn('flex items-center gap-2 text-sm', closed && 'cursor-not-allowed')}
              >
                <input
                  type="checkbox"
                  className="accent-primary size-4 disabled:opacity-50"
                  checked={chosen}
                  disabled={closed}
                  onChange={() => {
                    // Controlled: a building hidden by the search keeps its tick.
                    buildingField.onChange(
                      chosen ? chosenBuildings.filter((x) => x !== id) : [...chosenBuildings, id],
                    )
                    // A building without a primary takes no backup yet, so its first staff is the primary.
                    const mine = accountId !== null && staff?.primary?.id === accountId
                    const others = primaryField.value.filter((x) => x !== id)
                    primaryField.onChange(
                      !chosen && !elsewhere && (missing(b.id) || mine) ? [...others, id] : others,
                    )
                  }}
                />
                <Icon name="building" className="text-muted" />
                {b.name}
                {missing(b.id) && <Badge tone="warning">No primary</Badge>}
              </label>
              {role === 'staff' && chosen && (
                <Segmented
                  label={`Place in ${b.name}`}
                  options={elsewhere ? BACKUP_ONLY : STAFF_PLACES}
                  value={primaryField.value.includes(id) ? 'primary' : 'backup'}
                  onChange={(place) =>
                    primaryField.onChange(
                      place === 'primary'
                        ? [...primaryField.value.filter((x) => x !== id), id]
                        : primaryField.value.filter((x) => x !== id),
                    )
                  }
                />
              )}
              {role === 'staff' && (
                <PlaceNote
                  staff={staff}
                  accountId={accountId}
                  chosen={chosen}
                  primary={chosen && primaryField.value.includes(id)}
                  primaryOf={elsewhere && (chosen || closed) ? primaryName : undefined}
                />
              )}
            </li>
          )
        })}
      </ul>
    </FormSection>
  )
}

/**
 * Meeting note 18/11: the technician's specialties as a list (each with Remove) and a dropdown of the others; choosing
 * one adds it to the list.
 */
function SpecialtyPicker({
  control,
  specialties,
}: {
  control: Control<AccountFormValues>
  specialties: SpecialtyRef[]
}) {
  const { field } = useController({ control, name: 'specialtyIds' })
  const chosen = field.value
  const others = specialties.filter((s) => !chosen.includes(String(s.id)))
  return (
    <div className="flex flex-col gap-3">
      <span className="text-sm font-medium">Specialties</span>
      {chosen.length === 0 ? (
        <p className="text-muted text-sm">None.</p>
      ) : (
        <ul className="border-border rounded-card flex flex-col border">
          {chosen.map((id) => (
            <li
              key={id}
              className="border-rule flex items-center justify-between gap-3 border-b px-3 py-2 text-sm last:border-0"
            >
              <span className="flex items-center gap-2">
                <Icon name="wrench" className="text-muted" />
                {specialties.find((s) => String(s.id) === id)?.name ?? `#${id}`}
              </span>
              <Button
                variant="ghost"
                aria-label={`Remove ${specialties.find((s) => String(s.id) === id)?.name ?? 'specialty'}`}
                title="Remove"
                className="text-muted! hover:text-negative! w-8 px-0"
                onClick={() => field.onChange(chosen.filter((c) => c !== id))}
              >
                <Icon name="close" />
              </Button>
            </li>
          ))}
        </ul>
      )}
      {others.length > 0 && (
        <Select
          label="Add a specialty"
          className="max-w-72"
          value=""
          onChange={(e) => e.target.value && field.onChange([...chosen, e.target.value])}
        >
          <option value="">Choose…</option>
          {others.map((s) => (
            <option key={s.id} value={s.id}>
              {s.name}
            </option>
          ))}
        </Select>
      )}
    </div>
  )
}

const STAFF_PLACES = [
  { value: 'primary', label: 'Primary' },
  { value: 'backup', label: 'Backup' },
] as const

/** Already the primary of another building: only the backup place is left. */
const BACKUP_ONLY = STAFF_PLACES.map((p) => ({ ...p, disabled: p.value === 'primary' }))

/**
 * Council 21/12: who holds the building's two places now, and what saving this form does to them (who is replaced,
 * who leaves). The rules are checked again on the server.
 */
function PlaceNote({
  staff,
  accountId,
  chosen,
  primary,
  primaryOf,
}: {
  staff: BuildingStaff | undefined
  accountId: number | null
  chosen: boolean
  primary: boolean
  /** The other building this staff member is the primary of. */
  primaryOf: string | undefined
}) {
  if (!staff) return null
  const holder = (p: BuildingStaff['primary']) => (p && p.id !== accountId ? p : null)
  const oldPrimary = holder(staff.primary)
  const oldBackup = holder(staff.backup)
  const wasPrimary = staff.primary?.id === accountId && accountId !== null

  let warning: string | null = null
  if (chosen && !primary && !staff.primary && primaryOf) {
    warning = 'Needs another account as its primary first.'
  } else if (chosen && !primary && !staff.primary) {
    warning = 'Needs a primary first: choose Primary, or another account for it.'
  } else if (wasPrimary && (!chosen || !primary)) {
    warning = 'Is the primary here: choose another primary first.'
  } else if (chosen && primary && oldPrimary) {
    warning = `${oldPrimary.fullName} becomes backup${oldBackup ? `, ${oldBackup.fullName} leaves` : ''}.`
  } else if (chosen && !primary && oldBackup) {
    warning = `${oldBackup.fullName} leaves.`
  }

  return (
    <p className="text-muted flex basis-full flex-wrap items-center gap-x-3 gap-y-0.5 pl-6 text-xs">
      <span title="Primary" className="flex items-center gap-1">
        <Icon name="star" className="size-3.5" />
        <span className="sr-only">Primary:</span>
        {staff.primary?.fullName ?? '—'}
      </span>
      <span title="Backup" className="flex items-center gap-1">
        <Icon name="users" className="size-3.5" />
        <span className="sr-only">Backup:</span>
        {staff.backup?.fullName ?? '—'}
      </span>
      {primaryOf && <span className="basis-full">Already primary of {primaryOf}.</span>}
      {warning && <span className="text-warning basis-full">{warning}</span>}
    </p>
  )
}
