import { useMutation } from '@tanstack/react-query'
import { App, Button } from 'antd'
import { Link } from 'react-router'
import { DataTable, type Column } from '../../components/DataTable'
import { FilterBar } from '../../components/FilterBar'
import { Icon } from '../../components/Icon'
import { Notice, PageHead, Stats, StatusTag, TextLink } from '../../components/ui'
import { useListParams } from '../../hooks/useListParams'
import { invalidateBusinessData } from '../../services/queryClient'
import type { SyncConfiguration } from '../../types'
import { formatDateTime, formatNumber } from '../../utils/format'
import { statusOptions } from '../../utils/status'
import { setAllSyncStatus, useSyncConfigurations, useSyncConfigurationStats } from './api'

const columns: Column<SyncConfiguration>[] = [
  { key: 'deviceName', sortKey: 'deviceName', title: 'Tên thiết bị', render: (r) => <TextLink to={`/sync-management/${r.deviceId}`}>{r.deviceName}</TextLink> },
  { key: 'ipAddress', sortKey: 'ipAddress', title: 'Địa chỉ IP', render: (r) => <span className="mono">{r.ipAddress}</span> },
  { key: 'port', sortKey: 'port', title: 'Cổng mạng', render: (r) => r.port },
  { key: 'totalRecords', sortKey: 'totalRecords', title: 'Tổng số bản ghi', render: (r) => formatNumber(r.totalRecords) },
  { key: 'syncStatus', sortKey: 'syncStatus', title: 'Trạng thái đồng bộ', render: (r) => <StatusTag value={r.syncStatus} /> },
  {
    key: 'lastConnectedAt', sortKey: 'lastConnectedAt', title: 'Lần kết nối gần nhất', render: (r) => (
      <>{formatDateTime(r.lastConnectedAt)}{r.lastConnectionInfo && <><br /><span className="hint">{r.lastConnectionInfo}</span></>}</>
    ),
  },
  { key: 'lastSyncAt', sortKey: 'lastSyncAt', title: 'Lần đồng bộ gần nhất', render: (r) => formatDateTime(r.lastSyncAt) },
  { key: 'schedule', sortKey: 'schedule', title: 'Lịch chạy', render: (r) => r.schedule ?? 'Chưa cấu hình' },
  { key: 'isEnabled', sortKey: 'isEnabled', title: 'Trạng thái lịch', render: (r) => <StatusTag value={r.isEnabled ? 'Enabled' : 'Disabled'} /> },
  { key: 'nextSyncAt', sortKey: 'nextSyncAt', title: 'Lần chạy dự kiến', render: (r) => formatDateTime(r.nextSyncAt) },
  {
    key: 'actions', title: 'Thao tác', render: (r) => (
      <Link className="iconlink" title="Cấu hình" aria-label={`Cấu hình ${r.deviceName}`} to={`/sync-management/${r.deviceId}/edit`}><Icon name="edit" /></Link>
    ),
  },
]

export function SyncListPage() {
  const params = useListParams(['q', 'syncStatus', 'isEnabled'])
  const query = useSyncConfigurations(params.query)
  const stats = useSyncConfigurationStats().data
  const { message, modal } = App.useApp()
  const setAll = useMutation({
    mutationFn: setAllSyncStatus,
    onSuccess: ({ updated, skipped }) => {
      message.success(`Đã cập nhật ${updated} cấu hình${skipped ? `, bỏ qua ${skipped} (ngừng áp dụng hoặc chưa có lịch)` : ''}`)
      return invalidateBusinessData()
    },
    onError: (error) => message.error(error.message),
  })
  const confirmAll = (isEnabled: boolean) => modal.confirm({
    title: isEnabled ? 'Bật cấu hình cho tất cả thiết bị đang áp dụng và đã có lịch?' : 'Tạm dừng tất cả cấu hình đồng bộ?',
    okText: isEnabled ? 'Bật tất cả' : 'Tạm dừng tất cả',
    cancelText: 'Hủy',
    onOk: () => setAll.mutateAsync(isEnabled).catch(() => undefined),
  })

  return (
    <>
      <PageHead
        title="Danh sách đồng bộ" subtitle="Theo dõi cấu hình và kết quả đồng bộ của từng thiết bị."
        actions={(
          <>
            <Button icon={<Icon name="pause" />} onClick={() => confirmAll(false)}>Tạm dừng tất cả</Button>
            <Button type="primary" icon={<Icon name="play" />} onClick={() => confirmAll(true)}>Bật tất cả</Button>
          </>
        )}
      />
      <Notice>Lịch chạy chỉ được lưu cấu hình; hệ thống chưa thực thi lịch hoặc kết nối thiết bị thật.</Notice>
      <Stats items={[
        { label: 'Cấu hình đồng bộ', value: stats?.total, icon: 'sync' },
        { label: 'Đang bật', value: stats?.enabled, icon: 'play' },
        { label: 'Tạm dừng', value: stats?.disabled, icon: 'pause' },
      ]} />
      <DataTable
        tableKey="sync" heading="Cấu hình thiết bị" columns={columns} rowKey={(r) => r.deviceId} list={{ query, params }}
        filters={(
          <FilterBar params={params} fields={[
            { name: 'q', label: 'Tìm kiếm', placeholder: 'Tên thiết bị, IP...' },
            { name: 'syncStatus', label: 'Kết quả đồng bộ', type: 'select', options: statusOptions('Success', 'Partial', 'Failed', 'None') },
            { name: 'isEnabled', label: 'Trạng thái lịch', type: 'select', options: [{ value: 'true', label: 'Đã bật' }, { value: 'false', label: 'Tạm dừng' }] },
          ]} />
        )}
      />
    </>
  )
}
