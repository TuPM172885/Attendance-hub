import { useParams } from 'react-router'
import { BackButton, Details, PageHead, Panel, QueryView, StatusTag, TextLink } from '../../components/ui'
import { formatCalendarDate, formatDateTime } from '../../utils/format'
import { useAttendanceRecord } from './api'

export function AttendanceDetailPage() {
  const { id = '' } = useParams()
  return (
    <QueryView query={useAttendanceRecord(id)} backTo="/attendance-records">
      {(r) => (
        <>
          <PageHead title="Chi tiết bản ghi chấm công" subtitle={r.attendanceCode} actions={<BackButton to="/attendance-records" />} />
          <Panel title="Thông tin bản ghi" extra={<StatusTag value={r.importStatus} />}>
            <Details items={{
              'Mã chấm công': r.attendanceCode,
              'Ngày chấm công': formatCalendarDate(r.recordDate),
              'Giờ chấm công': r.recordTime,
              'Thiết bị': <TextLink to={`/devices/${r.deviceId}`}>{r.deviceName}</TextLink>,
              'Người import': r.importedBy,
              'Thời gian import': formatDateTime(r.importedAt),
              'Nguồn': r.source,
              'Phiên xử lý': r.syncHistoryId && <TextLink to={`/sync-history/${r.syncHistoryId}`}>#{r.syncHistoryId}</TextLink>,
            }} />
          </Panel>
        </>
      )}
    </QueryView>
  )
}
