import { createBrowserRouter } from 'react-router'
import { AccountDetailPage, AccountFormPage, AccountListPage, RolesPage } from '@/features/accounts'
import { ChangeEditorPage, ChangeListDetailPage, ChangeListsPage } from '@/features/asset-changes'
import { AssetDetailPage, AssetListPage, QrLabelsPage, QrLandingPage } from '@/features/assets'
import { AnalyticsPage } from '@/features/analytics'
import { AiActivityPage } from '@/features/ai-activity'
import { AuditLogPage } from '@/features/audit'
import { ChangePasswordPage, LoginPage, RequireAuth } from '@/features/auth'
import {
  CaseDetailPage,
  CaseQueuePage,
  EmergencyPage,
  MyRequestsPage,
  NewRequestPage,
  WorkOrderFormPage,
  WorkOrdersPage,
} from '@/features/cases'
import { CatalogPage } from '@/features/catalog'
import { ForbiddenPage, NotFoundPage, RouteErrorPage } from '@/features/errors/pages/ErrorPages'
import { FacilityTreePage } from '@/features/facilities'
import { HomePage } from '@/features/home/pages/HomePage'
import {
  ChecklistsPage,
  PlanDetailPage,
  PlanFormPage,
  PlansPage,
  TriggerDetailPage,
  TriggerFormPage,
} from '@/features/maintenance'
import { CalendarPage } from '@/features/schedule'
import { SlaSettingsPage } from '@/features/settings'
import { AppLayout } from '@/shared/layout/AppLayout'
import { AuthLayout } from '@/shared/layout/AuthLayout'
import { nameFirstEntry } from '@/shared/utils/trail'
import { paths } from './paths'

/**
 * Route tree. Rules:
 *  - Public pages go under AuthLayout without RequireAuth.
 *  - Signed-in pages go under AppLayout. Restrict by role with <RequireAuth roles={[...]}> on the route element,
 *    using the same roles as the API endpoint's [AuthorizeRoles] and the sidebar entry in navigation.ts.
 */
nameFirstEntry()

export const router = createBrowserRouter([
  {
    errorElement: <RouteErrorPage />,
    children: [
      {
        element: <AuthLayout />,
        children: [
          { path: paths.login, element: <LoginPage /> },
          {
            path: paths.changePassword,
            element: (
              <RequireAuth>
                <ChangePasswordPage />
              </RequireAuth>
            ),
          },
        ],
      },
      {
        element: (
          <RequireAuth>
            <AppLayout />
          </RequireAuth>
        ),
        children: [
          { path: paths.home, element: <HomePage /> },
          { path: paths.forbidden, element: <ForbiddenPage /> },
          // F3 — normal incident (role lists match navigation.ts and the future CasesController)
          {
            path: paths.myRequests,
            element: (
              <RequireAuth roles={['customer']}>
                <MyRequestsPage />
              </RequireAuth>
            ),
          },
          {
            path: paths.newRequest,
            element: (
              <RequireAuth roles={['customer']}>
                <NewRequestPage />
              </RequireAuth>
            ),
          },
          {
            path: paths.cases,
            element: (
              <RequireAuth roles={['staff', 'manager']}>
                <CaseQueuePage />
              </RequireAuth>
            ),
          },
          // The staff's work order form: approve (technician, window, tasks) and Edit (meeting 07/11)
          ...[paths.caseApprove, paths.caseEdit].map((path) => ({
            path,
            element: (
              <RequireAuth roles={['staff']}>
                <WorkOrderFormPage />
              </RequireAuth>
            ),
          })),
          // F6 — analytics. Meeting 07/11: not for the staff any more (their Home still shows their numbers).
          {
            path: paths.analytics,
            element: (
              <RequireAuth roles={['manager']}>
                <AnalyticsPage />
              </RequireAuth>
            ),
          },
          // F4 — emergency board. Meeting 07/11: the staff use Cases with the urgency filter.
          {
            path: paths.emergencies,
            element: (
              <RequireAuth roles={['manager']}>
                <EmergencyPage />
              </RequireAuth>
            ),
          },
          {
            path: paths.workOrders,
            element: (
              <RequireAuth roles={['technician']}>
                <WorkOrdersPage />
              </RequireAuth>
            ),
          },
          // Council 21/12: the technicians' week (ScheduleController: Staff, Manager, Technician)
          {
            path: paths.calendar,
            element: (
              <RequireAuth roles={['staff', 'manager', 'technician']}>
                <CalendarPage />
              </RequireAuth>
            ),
          },
          {
            path: paths.caseDetail,
            element: (
              <RequireAuth roles={['customer', 'staff', 'technician', 'manager']}>
                <CaseDetailPage />
              </RequireAuth>
            ),
          },
          // F1 — buildings and assets (FacilitiesController, AssetsController: read Staff/Manager/Admin; buildings Admin)
          ...[
            { path: paths.facilities, element: <FacilityTreePage /> },
            { path: paths.assetDetail, element: <AssetDetailPage /> },
            { path: paths.qrLabels, element: <QrLabelsPage /> },
          ].map((route) => ({
            ...route,
            element: (
              <RequireAuth roles={['staff', 'manager', 'admin']}>{route.element}</RequireAuth>
            ),
          })),
          // Meeting 07/11: the staff no longer browse the asset list.
          {
            path: paths.assets,
            element: (
              <RequireAuth roles={['manager', 'admin']}>
                <AssetListPage />
              </RequireAuth>
            ),
          },
          {
            path: paths.catalog,
            element: (
              <RequireAuth roles={['admin']}>
                <CatalogPage />
              </RequireAuth>
            ),
          },
          // F1, meeting note 18/11 — change lists of floors, rooms and assets (AssetChangesController):
          // the staff write them, a manager approves.
          ...[
            { path: paths.assetChanges, element: <ChangeListsPage /> },
            { path: paths.assetChangeDetail, element: <ChangeListDetailPage /> },
          ].map((route) => ({
            ...route,
            element: <RequireAuth roles={['staff', 'manager']}>{route.element}</RequireAuth>,
          })),
          ...[
            { path: paths.assetChangeDraft, element: <ChangeEditorPage /> },
            { path: paths.assetChangeEdit, element: <ChangeEditorPage /> },
          ].map((route) => ({
            ...route,
            element: <RequireAuth roles={['staff']}>{route.element}</RequireAuth>,
          })),
          // F2 — preventive maintenance (MaintenanceController)
          {
            path: paths.checklists,
            element: (
              <RequireAuth roles={['staff', 'manager']}>
                <ChecklistsPage />
              </RequireAuth>
            ),
          },
          ...[
            { path: paths.plans, element: <PlansPage /> },
            { path: paths.planDetail, element: <PlanDetailPage /> },
            { path: paths.planTrigger, element: <TriggerDetailPage /> },
          ].map((route) => ({
            ...route,
            element: <RequireAuth roles={['staff', 'manager']}>{route.element}</RequireAuth>,
          })),
          ...[
            { path: paths.planNew, element: <PlanFormPage /> },
            { path: paths.planEdit, element: <PlanFormPage /> },
            { path: paths.planTriggerNew, element: <TriggerFormPage /> },
            { path: paths.planTriggerEdit, element: <TriggerFormPage /> },
          ].map((route) => ({
            ...route,
            element: <RequireAuth roles={['staff']}>{route.element}</RequireAuth>,
          })),
          // AST-07: every role may scan a label
          { path: paths.qrLanding, element: <QrLandingPage /> },
          // Core — Administrator (AccountsController, AuditLogsController, PriorityLevelsController: Admin)
          ...[
            { path: paths.accounts, element: <AccountListPage /> },
            { path: paths.accountNew, element: <AccountFormPage mode="create" /> },
            { path: paths.accountDetail, element: <AccountDetailPage /> },
            { path: paths.accountEdit, element: <AccountFormPage mode="edit" /> },
            { path: paths.roles, element: <RolesPage /> },
            { path: paths.auditLog, element: <AuditLogPage /> },
            { path: paths.aiActivity, element: <AiActivityPage /> },
            { path: paths.slaSettings, element: <SlaSettingsPage /> },
          ].map((route) => ({
            ...route,
            element: <RequireAuth roles={['admin']}>{route.element}</RequireAuth>,
          })),
        ],
      },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
