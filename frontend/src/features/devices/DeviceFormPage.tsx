import { useMutation, useQuery } from '@tanstack/react-query'
import { App, Button, Form, Input, InputNumber, Select } from 'antd'
import { useEffect, useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { Icon } from '../../components/Icon'
import { BackButton, LinkButton, Notice, PageHead, QueryView } from '../../components/ui'
import { useUnsavedChanges } from '../../hooks/useUnsavedChanges'
import { get, type ApiError } from '../../services/apiClient'
import { useLookups } from '../../services/lookups'
import { invalidateBusinessData } from '../../services/queryClient'
import type { Device, DeviceRequest, PagedResult } from '../../types'
import { isIpAddress } from '../../utils/validation'
import { statusOptions } from '../../utils/status'
import { saveDevice, useDevice } from './api'

export function DeviceEditPage() {
  const { id = '' } = useParams()
  const query = useDevice(id)
  return <QueryView query={query} backTo="/devices">{(device) => <DeviceForm key={device.id} device={device} />}</QueryView>
}

export const DeviceCreatePage = () => <DeviceForm />

/** Which field a business error belongs to, so the message shows next to the input. */
const conflictFields: Record<string, keyof DeviceRequest> = {
  DEVICE_NUMBER_EXISTS: 'deviceNumber',
  DEVICE_ENDPOINT_EXISTS: 'ipAddress',
}

function DeviceForm({ device }: { device?: Device }) {
  const [form] = Form.useForm<DeviceRequest>()
  const navigate = useNavigate()
  const { message } = App.useApp()
  const lookups = useLookups()
  const setDirty = useUnsavedChanges()
  const [error, setError] = useState<string>()
  const cancelTo = device ? `/devices/${device.id}` : '/devices'

  // Suggest the next free number, as the prototype does.
  const highest = useQuery({
    queryKey: ['devices', 'highest-number'],
    queryFn: ({ signal }) => get<PagedResult<Device>>('/devices', { sortBy: 'deviceNumber', sortDirection: 'desc', pageSize: 1 }, signal),
    enabled: !device,
  }).data
  const defaultType = lookups.types[0]?.value
  useEffect(() => {
    if (device) return
    const suggested = Math.max(100, highest?.items[0]?.deviceNumber ?? 0) + 1
    if (highest && suggested <= 2147483647 && !form.isFieldTouched('deviceNumber')) form.setFieldValue('deviceNumber', suggested)
    if (defaultType && !form.getFieldValue('deviceTypeId')) form.setFieldValue('deviceTypeId', defaultType)
  }, [device, highest, defaultType, form])

  const save = useMutation({
    mutationFn: ({ values }: { values: DeviceRequest; again: boolean }) => saveDevice(device?.id, {
      ...values,
      organizationId: values.organizationId ?? null,
      locationId: values.locationId ?? null,
      note: values.note || null,
      serialNumber: values.serialNumber || null,
    }),
    onSuccess: async (saved, { again }) => {
      setDirty(false)
      message.success('Đã lưu thành công')
      if (again) form.resetFields()
      await invalidateBusinessData()
      if (!again) navigate(`/devices/${saved.id}`)
    },
    onError: (failure) => {
      const { code, fieldErrors, message: text } = failure as ApiError
      const fields = conflictFields[code] ? { [conflictFields[code]]: [text] } : fieldErrors
      form.setFields(Object.entries(fields).map(([name, errors]) => ({ name: name as keyof DeviceRequest, errors })))
      setError(text)
    },
  })

  const submit = async (again: boolean) => {
    setError(undefined)
    let values: DeviceRequest
    try { values = await form.validateFields() } catch { return }
    save.mutate({ values, again })
  }

  return (
    <>
      <PageHead
        title={device ? 'Chỉnh sửa thiết bị' : 'Tạo mới thiết bị'}
        subtitle="Khai báo thông tin nhận diện và kết nối máy chấm công." actions={<BackButton to={cancelTo} />}
      />
      <Form
        form={form} className="panel" layout="vertical" disabled={save.isPending}
        initialValues={device ?? { port: 4370, status: 'Active' }}
        onValuesChange={() => setDirty(true)} onFinish={() => submit(false)}
      >
        <div className="formbody">
          <h2>Thông tin thiết bị</h2>
          {(error || lookups.error) && <Notice kind="error">{error ?? lookups.error?.message}</Notice>}
          <div className="formgrid">
            <Form.Item name="deviceNumber" label="Số máy" rules={[{ required: true, message: 'Nhập số máy' }]}>
              <InputNumber min={1} max={2147483647} precision={0} controls={false} />
            </Form.Item>
            <Form.Item name="deviceName" label="Tên thiết bị" rules={[{ required: true, whitespace: true, message: 'Tên thiết bị không được để trống' }]}>
              <Input maxLength={255} />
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
              <Input placeholder="192.168.1.10" maxLength={45} />
            </Form.Item>
            <Form.Item name="port" label="Cổng mạng" rules={[{ required: true, message: 'Nhập cổng mạng' }]}>
              <InputNumber min={1} max={65535} precision={0} controls={false} />
            </Form.Item>
            <Form.Item name="serialNumber" label="Số serial"><Input maxLength={100} /></Form.Item>
            <Form.Item name="organizationId" label="Đơn vị sử dụng">
              <Select allowClear placeholder="Chọn đơn vị" options={lookups.organizations} loading={lookups.loading} />
            </Form.Item>
            <Form.Item name="locationId" label="Địa điểm đặt máy">
              <Select allowClear placeholder="Chọn địa điểm" options={lookups.locations} loading={lookups.loading} />
            </Form.Item>
            <Form.Item name="status" label="Trạng thái máy" rules={[{ required: true }]}>
              <Select options={statusOptions('Active', 'Inactive')} />
            </Form.Item>
            <Form.Item name="note" label="Ghi chú" className="spanall"><Input.TextArea rows={3} maxLength={4000} /></Form.Item>
          </div>
        </div>
        <div className="formfooter">
          <LinkButton to={cancelTo}>Hủy</LinkButton>
          {!device && <Button onClick={() => submit(true)}>Lưu và tạo tiếp</Button>}
          <Button type="primary" htmlType="submit" icon={<Icon name="check" />} loading={save.isPending}>Lưu thiết bị</Button>
        </div>
      </Form>
    </>
  )
}
