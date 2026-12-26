import { useMutation } from '@tanstack/react-query'
import { App, Button } from 'antd'
import { Link } from 'react-router'
import { DataTable, type Column } from '../../components/DataTable'
import { FilterBar } from '../../components/FilterBar'
import { Icon } from '../../components/Icon'
import { LinkButton, PageHead, Stats, StatusTag, TextLink } from '../../components/ui'
import { useListParams } from '../../hooks/useListParams'
import { downloadFile } from '../../services/apiClient'
import { asFilterOptions, useLookups } from '../../services/lookups'
import type { Device } from '../../types'
import { codeLabel } from '../../utils/format'
import { statusOptions } from '../../utils/status'
import { useDevices, useDeviceStats } from './api'

const rowActions = [['', 'Xem', 'eye'], ['/edit', 'Sửa', 'edit'], ['/delete', 'Xóa', 'trash']] as const

const columns: Column<Device>[] = [
  { key: 'deviceNumber', sortKey: 'deviceNumber', title: 'Số máy', render: (d) => <TextLink to={`/devices/${d.id}`}>{d.deviceNumber}</TextLink> },
  { key: 'deviceName', sortKey: 'deviceName', title: 'Tên thiết bị', render: (d) => <TextLink to={`/devices/${d.id}`}>{d.deviceName}</TextLink> },
  { key: 'ipAddress', sortKey: 'ipAddress', title: 'Địa chỉ IP', render: (d) => <span className="mono">{d.ipAddress}</span> },
  { key: 'port', sortKey: 'port', title: 'Cổng mạng', render: (d) => d.port },
  { key: 'type', sortKey: 'deviceTypeName', title: 'Loại thiết bị', render: (d) => d.deviceTypeName },
  { key: 'location', sortKey: 'locationName', title: 'Địa điểm đặt máy', render: (d) => codeLabel(d.locationCode, d.locationName) },
  { key: 'organization', sortKey: 'organizationName', title: 'Đơn vị sử dụng', render: (d) => codeLabel(d.organizationCode, d.organizationName) },
  { key: 'status', sortKey: 'status', title: 'Trạng thái máy', render: (d) => <StatusTag value={d.status} /> },
  { key: 'note', sortKey: 'note', title: 'Ghi chú', render: (d) => d.note ?? '—' },
  {
    key: 'actions', title: 'Thao tác', render: (d) => rowActions.map(([path, label, icon]) => (
      <Link key={label} className="iconlink" title={label} aria-label={`${label} ${d.deviceName}`} to={`/devices/${d.id}${path}`}>
        <Icon name={icon} />
      </Link>
    )),
  },
]

export function DeviceListPage() {
  const params = useListParams(['q', 'deviceTypeId', 'status', 'organizationId', 'locationId'])
  const query = useDevices(params.query)
  const stats = useDeviceStats().data
  const lookups = useLookups()
  const { message } = App.useApp()
  const exportCsv = useMutation({
    mutationFn: () => downloadFile('/devices/export', 'devices.csv', params.query),
    onSuccess: () => message.success('Đã tạo file CSV'),
    onError: (error) => message.error(error.message),
  })

  return (
    <>
      <PageHead
        title="Danh sách thiết bị" subtitle="Quản lý thông tin và trạng thái sử dụng của máy chấm công."
        actions={(
          <>
            <Button icon={<Icon name="download" />} loading={exportCsv.isPending} onClick={() => exportCsv.mutate()}>Xuất CSV</Button>
            <LinkButton to="/devices/new" icon="plus" primary>Tạo mới</LinkButton>
          </>
        )}
      />
      <Stats items={[
        { label: 'Tổng thiết bị', value: stats?.total, icon: 'device' },
        { label: 'Đang áp dụng', value: stats?.active, icon: 'check' },
        { label: 'Ngừng áp dụng', value: stats?.inactive, icon: 'pause' },
      ]} />
      <DataTable
        tableKey="devices" heading="Thiết bị chấm công" columns={columns} rowKey={(d) => d.id} list={{ query, params }}
        filters={(
          <FilterBar params={params} fields={[
            { name: 'q', label: 'Tìm kiếm', placeholder: 'Số máy, tên, địa chỉ IP...' },
            { name: 'deviceTypeId', label: 'Loại thiết bị', type: 'select', options: asFilterOptions(lookups.types) },
            { name: 'status', label: 'Trạng thái', type: 'select', options: statusOptions('Active', 'Inactive') },
            { name: 'organizationId', label: 'Đơn vị sử dụng', type: 'select', options: asFilterOptions(lookups.organizations) },
            { name: 'locationId', label: 'Địa điểm', type: 'select', options: asFilterOptions(lookups.locations) },
          ]} />
        )}
      />
    </>
  )
}
