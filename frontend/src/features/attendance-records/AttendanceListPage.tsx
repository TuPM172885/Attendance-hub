import { DataTable } from '../../components/DataTable'
import { FilterBar } from '../../components/FilterBar'
import { LinkButton, PageHead, Stats } from '../../components/ui'
import { useListParams } from '../../hooks/useListParams'
import { statusOptions } from '../../utils/status'
import { useDeviceOptions } from '../devices/api'
import { useAttendanceRecords, useAttendanceStats } from './api'
import { recordColumns } from './columns'

export function AttendanceListPage() {
  const params = useListParams(['q', 'fromDate', 'toDate', 'deviceId', 'importStatus'])
  const query = useAttendanceRecords(params.query)
  const stats = useAttendanceStats().data
  const devices = useDeviceOptions()
  return (
    <>
      <PageHead
        title="Danh sách dữ liệu chấm vân tay" subtitle="Bản ghi thời điểm chấm công, không chứa mẫu sinh trắc học."
        actions={<LinkButton to="/attendance-records/import" icon="upload" primary>Import dữ liệu</LinkButton>}
      />
      <Stats items={[
        { label: 'Tổng bản ghi', value: stats?.total, icon: 'data' },
        { label: 'Đã import', value: stats?.imported, icon: 'check' },
        { label: 'Thiết bị có dữ liệu', value: stats?.devicesWithData, icon: 'device' },
      ]} />
      <DataTable
        tableKey="records" heading="Dữ liệu chấm công" columns={recordColumns} rowKey={(r) => r.id} list={{ query, params }}
        filters={(
          <FilterBar params={params} fields={[
            { name: 'q', label: 'Mã chấm công', placeholder: 'Nhập mã chấm công' },
            { name: 'fromDate', label: 'Từ ngày', type: 'date' },
            { name: 'toDate', label: 'Đến ngày', type: 'date' },
            {
              name: 'deviceId', label: 'Thiết bị', type: 'select', loading: devices.isLoading,
              options: devices.data?.map((d) => ({ value: String(d.id), label: `${d.deviceNumber} · ${d.deviceName}` })),
            },
            { name: 'importStatus', label: 'Trạng thái', type: 'select', options: statusOptions('Imported', 'Pending') },
          ]} />
        )}
      />
    </>
  )
}
