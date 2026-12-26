import { DataTable, type Column } from '../../components/DataTable'
import { FilterBar } from '../../components/FilterBar'
import { PageHead, StatusTag, TextLink } from '../../components/ui'
import { useListParams } from '../../hooks/useListParams'
import type { SyncHistory } from '../../types'
import { formatDate, formatNumber, formatTime } from '../../utils/format'
import { statusOptions } from '../../utils/status'
import { useDeviceOptions } from '../devices/api'
import { useSyncHistories } from './api'

const columns: Column<SyncHistory>[] = [
  { key: 'id', sortKey: 'id', title: 'ID', render: (h) => <TextLink to={`/sync-history/${h.id}`}>{h.id}</TextLink> },
  { key: 'sourceName', sortKey: 'sourceName', title: 'Tên thiết bị / nguồn', render: (h) => h.sourceName },
  { key: 'status', sortKey: 'status', title: 'Trạng thái', render: (h) => <StatusTag value={h.status} /> },
  { key: 'message', sortKey: 'message', title: 'Nội dung', render: (h) => h.message },
  { key: 'totalRecords', sortKey: 'totalRecords', title: 'Tổng số bản ghi', render: (h) => formatNumber(h.totalRecords) },
  { key: 'date', sortKey: 'completedAt', title: 'Ngày đồng bộ', render: (h) => formatDate(h.completedAt) },
  { key: 'time', title: 'Thời gian đồng bộ', render: (h) => formatTime(h.completedAt) },
  { key: 'syncType', sortKey: 'syncType', title: 'Nguồn dữ liệu', render: (h) => h.syncType },
]

export function SyncHistoryListPage() {
  const params = useListParams(['q', 'deviceId', 'fromDate', 'toDate', 'status', 'syncType'])
  const query = useSyncHistories(params.query)
  const devices = useDeviceOptions()
  return (
    <>
      <PageHead title="Lịch sử đồng bộ" subtitle="Tra cứu kết quả xử lý dữ liệu theo từng phiên đồng bộ hoặc import." />
      <DataTable
        tableKey="history" heading="Nhật ký xử lý" columns={columns} rowKey={(h) => h.id} list={{ query, params }}
        filters={(
          <FilterBar params={params} fields={[
            { name: 'q', label: 'Thiết bị / nguồn', placeholder: 'Tìm theo tên...' },
            { name: 'fromDate', label: 'Từ ngày', type: 'date' },
            { name: 'toDate', label: 'Đến ngày', type: 'date' },
            { name: 'status', label: 'Trạng thái', type: 'select', options: statusOptions('Success', 'Partial', 'Failed') },
            { name: 'syncType', label: 'Nguồn dữ liệu', type: 'select', options: ['Auto', 'Manual', 'Import'].map((value) => ({ value, label: value })) },
            {
              name: 'deviceId', label: 'Máy chấm công', type: 'select', loading: devices.isLoading,
              options: devices.data?.map((d) => ({ value: String(d.id), label: `${d.deviceNumber} · ${d.deviceName}` })),
            },
          ]} />
        )}
      />
    </>
  )
}
