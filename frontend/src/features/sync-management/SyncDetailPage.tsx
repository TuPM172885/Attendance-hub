import { useParams } from 'react-router'
import { BackButton, Details, LinkButton, PageHead, Panel, QueryView, StatusTag, TextLink } from '../../components/ui'
import { formatDateTime, formatNumber } from '../../utils/format'
import { useSyncConfiguration } from './api'

export function SyncDetailPage() {
  const { id = '' } = useParams()
  return (
    <QueryView query={useSyncConfiguration(id)} backTo="/sync-management">
      {(c) => (
        <>
          <PageHead
            title="Chi tiết cấu hình đồng bộ" subtitle={c.deviceName}
            actions={(
              <>
                <BackButton to="/sync-management" />
                <LinkButton to={`/sync-management/${c.deviceId}/edit`} icon="edit" primary>Chỉnh sửa</LinkButton>
              </>
            )}
          />
          <Panel>
            <Details items={{
              'Thiết bị': <TextLink to={`/devices/${c.deviceId}`}>{c.deviceName}</TextLink>,
              'Địa chỉ IP': c.ipAddress,
              'Cổng mạng': c.port,
              'Lịch chạy': c.schedule,
              'Trạng thái lịch': <StatusTag value={c.isEnabled ? 'Enabled' : 'Disabled'} />,
              'Lần kết nối gần nhất': formatDateTime(c.lastConnectedAt),
              'Nội dung kết nối': c.lastConnectionInfo,
              'Lần đồng bộ gần nhất': formatDateTime(c.lastSyncAt),
              'Tổng bản ghi lần gần nhất': formatNumber(c.totalRecords),
              'Trạng thái đồng bộ': <StatusTag value={c.syncStatus} />,
              'Lần chạy dự kiến': formatDateTime(c.nextSyncAt),
            }} />
          </Panel>
        </>
      )}
    </QueryView>
  )
}
