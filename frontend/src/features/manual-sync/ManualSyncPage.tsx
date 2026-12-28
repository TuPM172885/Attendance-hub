import { useMutation } from '@tanstack/react-query'
import { App, Button, DatePicker, Form, Input, InputNumber, Select } from 'antd'
import dayjs, { type Dayjs } from 'dayjs'
import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router'
import { DataTable, type Column } from '../../components/DataTable'
import { Icon } from '../../components/Icon'
import { Notice, PageHead } from '../../components/ui'
import { useLookups } from '../../services/lookups'
import { invalidateBusinessData } from '../../services/queryClient'
import type { Device, ManualPreview, ManualPreviewItem } from '../../types'
import { formatCalendarDate, formatDateTime, formatNumber, todayInVietnam } from '../../utils/format'
import { isIpAddress } from '../../utils/validation'
import { useDeviceOptions } from '../devices/api'
import { connectDevice, executeManualSync } from './api'

const MAX_DAYS = 31

const columns: Column<ManualPreviewItem>[] = [
  { key: 'eventTime', title: 'Thời gian', render: (r) => formatDateTime(r.eventTime) },
  { key: 'ipAddress', title: 'Địa chỉ IP', render: (r) => r.ipAddress },
  { key: 'port', title: 'Cổng mạng', render: (r) => r.port },
  { key: 'serialNumber', title: 'Số serial', render: (r) => r.serialNumber ?? '—' },
  { key: 'deviceUserId', title: 'ID người dùng', render: (r) => r.deviceUserId },
  { key: 'recordDate', title: 'Date Only Record', render: (r) => formatCalendarDate(r.recordDate) },
  { key: 'recordTime', title: 'Time Only Record', render: (r) => r.recordTime },
]

interface Values {
  deviceId?: number
  deviceTypeId: number
  ipAddress: string
  port: number
  password?: string
  attendanceCode?: string
  fromDate?: Dayjs | null
  toDate?: Dayjs | null
}

const endpointOf = (device: Device) => ({
  deviceId: device.id, deviceTypeId: device.deviceTypeId, ipAddress: device.ipAddress, port: device.port,
})

export function ManualSyncPage() {
  const [form] = Form.useForm<Values>()
  const navigate = useNavigate()
  const { message } = App.useApp()
  const lookups = useLookups()
  const devices = useDeviceOptions('Active')
  const [preview, setPreview] = useState<ManualPreview>()
  // Bumped by every edit, so a slow response for old input is ignored.
  const revision = useRef(0)

  const connect = useMutation({
    mutationFn: ({ values }: { values: Values; revision: number }) => connectDevice({
      deviceId: values.deviceId ?? null,
      deviceTypeId: values.deviceTypeId,
      ipAddress: values.ipAddress,
      port: values.port,
      // Simulated types have no device to send a password to, so it stays in the browser.
      password: values.deviceTypeId === lookups.zkTecoTypeId ? values.password?.trim() || null : null,
      attendanceCode: values.attendanceCode?.trim() || null,
      fromDate: values.fromDate?.format('YYYY-MM-DD') ?? null,
      toDate: values.toDate?.format('YYYY-MM-DD') ?? null,
    }),
    onSuccess: (result, sent) => {
      if (sent.revision !== revision.current) return
      setPreview(result)
      message.success(result.isSimulated
        ? `Kết nối giả lập thành công · ${result.totalRecords} bản ghi mẫu`
        : `Kết nối thành công · ${result.totalRecords} bản ghi`)
      return invalidateBusinessData()
    },
  })
  const execute = useMutation({
    mutationFn: executeManualSync,
    onSuccess: async (result) => {
      message.success(result.message)
      await invalidateBusinessData()
      navigate(`/sync-history/${result.historyId}`)
    },
    onError: () => setPreview(undefined),
  })

  const discardPreview = () => {
    revision.current++
    setPreview(undefined)
    connect.reset()
    execute.reset()
  }

  const firstDevice = devices.data?.[0]
  useEffect(() => {
    if (firstDevice && !form.isFieldsTouched()) form.setFieldsValue(endpointOf(firstDevice))
  }, [firstDevice, form])

  const typeId = Form.useWatch('deviceTypeId', form)
  const isReal = typeId !== undefined && typeId === lookups.zkTecoTypeId
  // A real device gives its whole log unless dates are picked; sample data always needs a day.
  useEffect(() => {
    const day = isReal ? null : dayjs(todayInVietnam())
    form.setFieldsValue({ fromDate: day, toDate: day })
  }, [isReal, form])

  const error = connect.error ?? execute.error ?? devices.error ?? lookups.error
  return (
    <>
      <PageHead title="Đồng bộ thủ công" subtitle="Truy xuất bản ghi chấm công từ thiết bị đã khai báo." />
      {isReal
        ? <Notice>Kết nối trực tiếp tới máy ZKTeco để đọc log. Dữ liệu trên máy không bị xóa hay thay đổi.</Notice>
        : <Notice kind="warning">Chế độ giả lập: không gửi thông tin mạng hoặc mật khẩu tới máy chấm công. Dữ liệu trả về là dữ liệu mẫu.</Notice>}
      {error && <Notice kind="error">{error.message}</Notice>}
      <Form
        form={form} className="panel" layout="vertical" disabled={connect.isPending || execute.isPending}
        initialValues={{ port: 4370, fromDate: dayjs(todayInVietnam()), toDate: dayjs(todayInVietnam()) }}
        onValuesChange={(changed: Partial<Values>) => {
          discardPreview()
          if ('deviceId' in changed) {
            const device = devices.data?.find((item) => item.id === changed.deviceId)
            if (device) form.setFieldsValue(endpointOf(device))
          } else if ('ipAddress' in changed || 'port' in changed || 'deviceTypeId' in changed) {
            // A hand-typed endpoint is matched by the API; keeping the picked device would contradict it.
            form.setFieldValue('deviceId', undefined)
          }
        }}
        onFinish={(values) => {
          discardPreview()
          connect.mutate({ values, revision: revision.current })
        }}
      >
        <div className="syncform">
          <Form.Item name="deviceId" label="Chọn thiết bị">
            <Select
              allowClear placeholder="Nhập thủ công" loading={devices.isLoading} showSearch={{ optionFilterProp: 'label' }}
              options={devices.data?.map((d) => ({ value: d.id, label: `${d.deviceNumber} · ${d.deviceName}` }))}
            />
          </Form.Item>
          <Form.Item name="deviceTypeId" label="Loại thiết bị" rules={[{ required: true, message: 'Chọn loại thiết bị' }]}>
            <Select options={lookups.types} loading={lookups.loading} />
          </Form.Item>
          <Form.Item
            name="ipAddress" label="Địa chỉ IP"
            rules={[{ required: true, message: 'Nhập địa chỉ IP' }, {
              validator: (_, value) => !value || isIpAddress(value) ? Promise.resolve() : Promise.reject(new Error('Địa chỉ IP không hợp lệ')),
            }]}
          >
            <Input maxLength={45} />
          </Form.Item>
          <Form.Item name="port" label="Cổng mạng" rules={[{ required: true, message: 'Nhập cổng mạng' }]}>
            <InputNumber min={1} max={65535} precision={0} controls={false} />
          </Form.Item>
          <Form.Item name="password" label="Mật khẩu"><Input.Password placeholder="Không bắt buộc" autoComplete="off" /></Form.Item>
          <Form.Item name="attendanceCode" label="Mã chấm công"><Input maxLength={50} placeholder="Để trống lấy tất cả" /></Form.Item>
          <Form.Item name="fromDate" label="Từ ngày" rules={[{ required: !isReal, message: 'Chọn từ ngày' }]}>
            <DatePicker format="DD/MM/YYYY" allowClear={isReal} placeholder={isReal ? 'Để trống lấy tất cả' : undefined} />
          </Form.Item>
          <Form.Item
            name="toDate" label="Đến ngày" dependencies={['fromDate']}
            rules={[{ required: !isReal, message: 'Chọn đến ngày' }, ({ getFieldValue }) => ({
              validator: (_, value?: Dayjs) => {
                const days = value && getFieldValue('fromDate') ? value.diff(getFieldValue('fromDate'), 'day') : 0
                if (days < 0) return Promise.reject(new Error('Đến ngày phải sau từ ngày'))
                if (!isReal && days >= MAX_DAYS) return Promise.reject(new Error(`Tối đa ${MAX_DAYS} ngày`))
                return Promise.resolve()
              },
            })]}
          >
            <DatePicker format="DD/MM/YYYY" allowClear={isReal} placeholder={isReal ? 'Để trống lấy tất cả' : undefined} />
          </Form.Item>
          <div className="spanall actions right">
            <Button type="primary" htmlType="submit" icon={<Icon name="wifi" />} loading={connect.isPending}>{isReal ? 'Kết nối thiết bị' : 'Kết nối giả lập'}</Button>
          </div>
        </div>
      </Form>
      {preview && preview.items.length < preview.totalRecords && (
        <Notice>Bảng chỉ hiện {formatNumber(preview.items.length)} bản ghi mới nhất. Khi đồng bộ, cả {formatNumber(preview.totalRecords)} bản ghi đều được lưu.</Notice>
      )}
      <DataTable
        tableKey="manual" heading="Dữ liệu truy xuất" columns={columns} rowKey={(r) => r.rowNumber}
        rows={preview?.items ?? []} count={preview?.totalRecords} loading={connect.isPending}
        emptyTitle="Chưa có dữ liệu truy xuất" emptySubtitle={preview
          ? 'Thiết bị không có bản ghi nào khớp điều kiện.'
          : isReal ? 'Nhấn Kết nối thiết bị để đọc log chấm công.' : 'Nhấn Kết nối giả lập để xem dữ liệu mẫu.'}
        toolbar={(
          <>
            <Button
              type="primary" icon={<Icon name="sync" />} disabled={!preview?.totalRecords} loading={execute.isPending}
              onClick={() => preview && execute.mutate(preview.previewId)}
            >
              Đồng bộ dữ liệu
            </Button>
            <Button icon={<Icon name="reset" />} disabled title="Chưa hỗ trợ điều khiển thiết bị thật">Khởi động lại thiết bị</Button>
          </>
        )}
      />
    </>
  )
}
