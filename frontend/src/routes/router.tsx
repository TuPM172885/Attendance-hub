import { createBrowserRouter, Navigate } from 'react-router'
import { NotFound } from '../components/ui'
import { AttendanceDetailPage } from '../features/attendance-records/AttendanceDetailPage'
import { AttendanceImportPage } from '../features/attendance-records/AttendanceImportPage'
import { AttendanceListPage } from '../features/attendance-records/AttendanceListPage'
import { DeviceDeletePage } from '../features/devices/DeviceDeletePage'
import { DeviceDetailPage } from '../features/devices/DeviceDetailPage'
import { DeviceCreatePage, DeviceEditPage } from '../features/devices/DeviceFormPage'
import { DeviceListPage } from '../features/devices/DeviceListPage'
import { ManualSyncPage } from '../features/manual-sync/ManualSyncPage'
import { SyncHistoryDetailPage } from '../features/sync-history/SyncHistoryDetailPage'
import { SyncHistoryListPage } from '../features/sync-history/SyncHistoryListPage'
import { SyncDetailPage } from '../features/sync-management/SyncDetailPage'
import { SyncEditPage } from '../features/sync-management/SyncEditPage'
import { SyncListPage } from '../features/sync-management/SyncListPage'
import { AppLayout } from '../layouts/AppLayout'

export const router = createBrowserRouter([
  {
    element: <AppLayout />,
    children: [
      { index: true, element: <Navigate to="/devices" replace /> },
      { path: 'devices', element: <DeviceListPage /> },
      { path: 'devices/new', element: <DeviceCreatePage /> },
      { path: 'devices/:id', element: <DeviceDetailPage /> },
      { path: 'devices/:id/edit', element: <DeviceEditPage /> },
      { path: 'devices/:id/delete', element: <DeviceDeletePage /> },
      { path: 'sync-management', element: <SyncListPage /> },
      { path: 'sync-management/:id', element: <SyncDetailPage /> },
      { path: 'sync-management/:id/edit', element: <SyncEditPage /> },
      { path: 'manual-sync', element: <ManualSyncPage /> },
      { path: 'sync-history', element: <SyncHistoryListPage /> },
      { path: 'sync-history/:id', element: <SyncHistoryDetailPage /> },
      { path: 'attendance-records', element: <AttendanceListPage /> },
      { path: 'attendance-records/import', element: <AttendanceImportPage /> },
      { path: 'attendance-records/:id', element: <AttendanceDetailPage /> },
      { path: '*', element: <NotFound /> },
    ],
  },
])
