export interface PagedResult<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalRecords: number
  totalPages: number
}

export type DeviceStatus = 'Active' | 'Inactive'
export type SyncStatus = 'Success' | 'Partial' | 'Failed'
export type LatestSyncStatus = 'None' | SyncStatus
export type SyncType = 'Auto' | 'Manual' | 'Import'
export type ImportStatus = 'Pending' | 'Imported'

export interface Organization { id: number; code: string; name: string; isActive: boolean }
export interface Location { id: number; code: string; name: string; address: string | null; isActive: boolean }
export interface DeviceType { id: number; code: string; name: string; description: string | null }

export interface DeviceRequest {
  deviceNumber: number
  deviceName: string
  ipAddress: string
  port: number
  deviceTypeId: number
  organizationId: number | null
  locationId: number | null
  status: DeviceStatus
  note: string | null
  serialNumber: string | null
}

export interface Device extends DeviceRequest {
  id: number
  deviceTypeName: string
  organizationCode: string | null
  organizationName: string | null
  locationCode: string | null
  locationName: string | null
  createdAt: string
  updatedAt: string | null
}

export interface DeviceStats { total: number; active: number; inactive: number }

export interface SyncConfiguration {
  deviceId: number
  deviceName: string
  deviceStatus: DeviceStatus
  ipAddress: string
  port: number
  totalRecords: number
  syncStatus: LatestSyncStatus
  lastConnectedAt: string | null
  lastConnectionInfo: string | null
  lastSyncAt: string | null
  schedule: string | null
  isEnabled: boolean
  nextSyncAt: string | null
}

export interface SyncConfigurationStats { total: number; enabled: number; disabled: number }

export interface SyncHistory {
  id: number
  deviceId: number | null
  sourceName: string
  status: SyncStatus
  message: string
  totalRecords: number
  successRecords: number
  failedRecords: number
  skippedRecords: number
  startedAt: string
  completedAt: string
  syncType: SyncType
  executedBy: string
  isSimulated: boolean
}

export interface AttendanceRecord {
  id: number
  attendanceCode: string
  deviceId: number
  deviceName: string
  eventTime: string
  recordDate: string
  recordTime: string
  importStatus: ImportStatus
  importedBy: string
  importedAt: string
  syncHistoryId: number | null
  source: 'Demo' | SyncType
}

export interface AttendanceStats { total: number; imported: number; devicesWithData: number }

export interface BatchResult {
  historyId: number
  status: SyncStatus
  totalRecords: number
  successRecords: number
  failedRecords: number
  skippedRecords: number
  isSimulated: boolean
  message: string
}

export interface ManualConnectRequest {
  deviceId: number | null
  deviceTypeId: number
  ipAddress: string
  port: number
  password: string | null
  attendanceCode: string | null
  /** Null reads everything on the device; only real devices accept it. */
  fromDate: string | null
  toDate: string | null
}

export interface ManualPreviewItem {
  /** Added by the client: two punches can be equal in every other field. */
  rowNumber: number
  deviceId: number
  eventTime: string
  ipAddress: string
  port: number
  serialNumber: string | null
  deviceUserId: string
  recordDate: string
  recordTime: string
}

export interface ManualPreview {
  previewId: string
  isSimulated: boolean
  expiresAt: string
  totalRecords: number
  items: ManualPreviewItem[]
}

export interface ImportPreviewItem {
  rowNumber: number
  attendanceCode: string | null
  deviceId: number | null
  deviceNumber: string | null
  deviceName: string | null
  ipAddress: string | null
  port: number | null
  serialNumber: string | null
  eventTime: string | null
  recordDate: string | null
  recordTime: string | null
  status: 'Valid' | 'Error' | 'Duplicate'
  errorMessage: string | null
}

export interface ImportPreview {
  previewId: string
  expiresAt: string
  totalRecords: number
  validRecords: number
  failedRecords: number
  skippedRecords: number
  previewTruncated: boolean
  items: ImportPreviewItem[]
}
