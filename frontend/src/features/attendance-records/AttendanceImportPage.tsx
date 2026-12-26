import { useMutation } from '@tanstack/react-query'
import { App, Button } from 'antd'
import { useRef } from 'react'
import { useNavigate } from 'react-router'
import { DataTable, type Column } from '../../components/DataTable'
import { Icon } from '../../components/Icon'
import { BackButton, Notice, PageHead, StatusTag } from '../../components/ui'
import { downloadFile } from '../../services/apiClient'
import { invalidateBusinessData } from '../../services/queryClient'
import type { ImportPreviewItem } from '../../types'
import { formatCalendarDate, formatNumber } from '../../utils/format'
import { commitImport, previewImport } from './api'

const columns: Column<ImportPreviewItem>[] = [
  { key: 'rowNumber', title: 'Dòng', render: (r) => r.rowNumber },
  { key: 'status', title: 'Kết quả', render: (r) => <StatusTag value={r.status} /> },
  { key: 'errorMessage', title: 'Chi tiết', render: (r) => r.errorMessage ?? '—' },
  { key: 'attendanceCode', title: 'Mã chấm công', render: (r) => r.attendanceCode || '—' },
  { key: 'date', title: 'Ngày', render: (r) => formatCalendarDate(r.recordDate) },
  { key: 'time', title: 'Giờ', render: (r) => r.recordTime ?? '—' },
  { key: 'deviceNumber', title: 'Số máy', render: (r) => r.deviceNumber || '—' },
  { key: 'deviceName', title: 'Thiết bị', render: (r) => r.deviceName ?? '—' },
  { key: 'ipAddress', title: 'Địa chỉ IP', render: (r) => r.ipAddress ?? '—' },
  { key: 'port', title: 'Cổng mạng', render: (r) => r.port ?? '—' },
  { key: 'serialNumber', title: 'Số serial', render: (r) => r.serialNumber ?? '—' },
]

export function AttendanceImportPage() {
  const navigate = useNavigate()
  const { message } = App.useApp()
  const input = useRef<HTMLInputElement>(null)
  const preview = useMutation({ mutationFn: previewImport })
  const commit = useMutation({
    mutationFn: commitImport,
    onSuccess: async (result) => {
      message.success(result.message)
      await invalidateBusinessData()
      navigate(`/sync-history/${result.historyId}`)
    },
  })
  const template = useMutation({
    mutationFn: () => downloadFile('/attendance-records/import/template', 'attendance-template.csv'),
    onError: (error) => message.error(error.message),
  })
  const data = preview.data

  const selectFile = (file: File | undefined) => {
    commit.reset()
    if (file) preview.mutate(file)
    else preview.reset()
    // Lets the same file be picked again after it was corrected on disk.
    if (input.current) input.current.value = ''
  }

  return (
    <>
      <PageHead
        title="Import dữ liệu chấm công" subtitle="Tải file CSV, kiểm tra trước khi ghi dữ liệu vào hệ thống."
        actions={(
          <>
            <BackButton to="/attendance-records" />
            <Button icon={<Icon name="download" />} loading={template.isPending} onClick={() => template.mutate()}>Tải file mẫu</Button>
          </>
        )}
      />
      <section className="panel">
        <div className="formbody">
          <Notice>
            File CSV UTF-8 gồm 4 cột: attendance_code, date (YYYY-MM-DD), time (HH:mm:ss), device_number. Tối đa 2 MB và 10.000 dòng.
            Không chứa dữ liệu vân tay hoặc thông tin cá nhân thật.
          </Notice>
          <div className="filebox">
            <Icon name="upload" size={32} />
            <h2><label htmlFor="csvfile">Chọn tệp CSV</label></h2>
            <input
              ref={input} id="csvfile" type="file" accept=".csv,text/csv" disabled={preview.isPending || commit.isPending}
              onChange={(event) => selectFile(event.target.files?.[0])}
            />
            {preview.variables && <p className="hint">{preview.isPending ? 'Đang kiểm tra' : 'Tệp đã chọn'}: {preview.variables.name}</p>}
          </div>
        </div>
      </section>
      {preview.error && <Notice kind="error">{preview.error.message}</Notice>}
      {commit.error && <Notice kind="error">{commit.error.message}</Notice>}
      {data && (
        <Notice kind={data.failedRecords ? 'warning' : ''}>
          Tổng: {formatNumber(data.totalRecords)} · Hợp lệ: {formatNumber(data.validRecords)} · Trùng lặp: {formatNumber(data.skippedRecords)} · Lỗi: {formatNumber(data.failedRecords)}
          {data.previewTruncated && ` · Bảng dưới chỉ hiển thị ${data.items.length} dòng mẫu, khi xác nhận sẽ ghi toàn bộ dòng hợp lệ.`}
          {!data.validRecords && ' · Không có dòng hợp lệ mới nên không thể xác nhận.'}
        </Notice>
      )}
      <DataTable
        tableKey="import" heading="Xem trước dữ liệu" columns={columns} rowKey={(r) => r.rowNumber}
        rows={data?.items ?? []} count={data?.totalRecords} loading={preview.isPending}
        emptyTitle="Chưa có bản ghi xem trước" emptySubtitle="Chọn tệp CSV để kiểm tra dữ liệu."
        toolbar={(
          <Button
            type="primary" icon={<Icon name="check" />} loading={commit.isPending} disabled={!data?.validRecords}
            onClick={() => data && commit.mutate(data.previewId)}
          >
            Xác nhận import
          </Button>
        )}
      />
    </>
  )
}
