import type { Column } from '../../components/DataTable'
import { StatusTag, TextLink } from '../../components/ui'
import type { AttendanceRecord } from '../../types'
import { formatCalendarDate, formatDateTime } from '../../utils/format'

export const recordColumns: Column<AttendanceRecord>[] = [
  { key: 'attendanceCode', sortKey: 'attendanceCode', title: 'Mã chấm công', render: (r) => <TextLink to={`/attendance-records/${r.id}`}>{r.attendanceCode}</TextLink> },
  { key: 'date', sortKey: 'eventTime', title: 'Ngày chấm công', render: (r) => formatCalendarDate(r.recordDate) },
  { key: 'time', title: 'Giờ chấm công', render: (r) => r.recordTime },
  { key: 'deviceName', sortKey: 'deviceName', title: 'Thiết bị chấm công', render: (r) => r.deviceName },
  { key: 'importStatus', sortKey: 'importStatus', title: 'Trạng thái import', render: (r) => <StatusTag value={r.importStatus} /> },
  { key: 'importedBy', sortKey: 'importedBy', title: 'Người import', render: (r) => r.importedBy },
  { key: 'importedAt', sortKey: 'importedAt', title: 'Thời gian import', render: (r) => formatDateTime(r.importedAt) },
]
