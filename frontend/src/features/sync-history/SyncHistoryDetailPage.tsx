import { useParams } from 'react-router'
import { DataTable } from '../../components/DataTable'
import { BackButton, Details, PageHead, Panel, QueryView, StatusTag, TextLink } from '../../components/ui'
import { useListParams } from '../../hooks/useListParams'
import type { SyncHistory } from '../../types'
import { formatDateTime, formatNumber } from '../../utils/format'
import { recordColumns } from '../attendance-records/columns'
import { useSyncHistory, useSyncHistoryRecords } from './api'

export function SyncHistoryDetailPage() {
  const { id = '' } = useParams()
  return <QueryView query={useSyncHistory(id)} backTo="/sync-history">{(history) => <HistoryDetail history={history} />}</QueryView>
}

function HistoryDetail({ history }: { history: SyncHistory }) {
  const params = useListParams([])
  const query = useSyncHistoryRecords(history.id, params.query)
  return (
    <>
      <PageHead title={`Chi tiết lịch sử #${history.id}`} subtitle={history.sourceName} actions={<BackButton to="/sync-history" />} />
      <Panel title="Thông tin phiên xử lý" extra={<StatusTag value={history.status} />}>
        <Details items={{
          'ID': history.id,
          'Thiết bị / nguồn': history.deviceId ? <TextLink to={`/devices/${history.deviceId}`}>{history.sourceName}</TextLink> : history.sourceName,
          'Nội dung': history.message,
          'Tổng số': formatNumber(history.totalRecords),
          'Thành công': formatNumber(history.successRecords),
          'Thất bại': formatNumber(history.failedRecords),
          'Bỏ qua': formatNumber(history.skippedRecords),
          'Bắt đầu': formatDateTime(history.startedAt),
          'Kết thúc': formatDateTime(history.completedAt),
          'Phương thức': history.syncType,
          'Người thực hiện': history.executedBy,
          'Mô phỏng': history.isSimulated ? 'Có' : 'Không',
        }} />
      </Panel>
      <DataTable
        tableKey="historyrecords" heading="Bản ghi được lưu" columns={recordColumns} rowKey={(r) => r.id} list={{ query, params }}
        emptyTitle="Không có bản ghi" emptySubtitle="Phiên này không lưu bản ghi chấm công nào."
      />
    </>
  )
}
