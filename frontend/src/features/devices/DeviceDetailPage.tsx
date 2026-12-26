import { useParams } from 'react-router'
import { BackButton, Details, LinkButton, PageHead, Panel, QueryView, StatusTag, TextLink } from '../../components/ui'
import type { Device } from '../../types'
import { codeLabel, formatDateTime, formatNumber } from '../../utils/format'
import { useSyncConfiguration } from '../sync-management/api'
import { useDevice, useDeviceUsage } from './api'

export function DeviceDetailPage() {
  const { id = '' } = useParams()
  return <QueryView query={useDevice(id)} backTo="/devices">{(device) => <DeviceDetail device={device} />}</QueryView>
}

function DeviceDetail({ device }: { device: Device }) {
  const configuration = useSyncConfiguration(String(device.id)).data
  const usage = useDeviceUsage(device.id).data
  return (
    <>
      <PageHead
        title={device.deviceName} subtitle={`Thiết bị #${device.deviceNumber}`}
        actions={(
          <>
            <BackButton to="/devices" />
            <LinkButton to={`/devices/${device.id}/edit`} icon="edit" primary>Chỉnh sửa</LinkButton>
            <LinkButton to={`/devices/${device.id}/delete`} icon="trash">Xóa</LinkButton>
          </>
        )}
      />
      <Panel title="Thông tin thiết bị" extra={<StatusTag value={device.status} />}>
        <Details items={{
          'Số máy': device.deviceNumber,
          'Tên thiết bị': device.deviceName,
          'Loại thiết bị': device.deviceTypeName,
          'Địa chỉ IP': device.ipAddress,
          'Cổng mạng': device.port,
          'Số serial': device.serialNumber,
          'Đơn vị sử dụng': codeLabel(device.organizationCode, device.organizationName),
          'Địa điểm đặt máy': codeLabel(device.locationCode, device.locationName),
          'Ghi chú': device.note,
          'Ngày tạo': formatDateTime(device.createdAt),
          'Ngày cập nhật': formatDateTime(device.updatedAt),
        }} />
      </Panel>
      <Panel title="Thông tin đồng bộ" extra={<LinkButton to={`/sync-management/${device.id}/edit`} icon="edit">Cấu hình</LinkButton>}>
        <Details items={{
          'Lịch chạy': configuration && (configuration.schedule ?? 'Chưa cấu hình'),
          'Trạng thái lịch': configuration && <StatusTag value={configuration.isEnabled ? 'Enabled' : 'Disabled'} />,
          'Lần đồng bộ gần nhất': formatDateTime(configuration?.lastSyncAt),
          'Trạng thái lần gần nhất': configuration && <StatusTag value={configuration.syncStatus} />,
          'Bản ghi chấm công': usage && formatNumber(usage.records),
          'Lịch sử': <TextLink to={`/sync-history?deviceId=${device.id}`}>Xem lịch sử</TextLink>,
        }} />
      </Panel>
    </>
  )
}
