import { useMutation } from '@tanstack/react-query'
import { App, Button, Form, Input, Select } from 'antd'
import { useNavigate, useParams } from 'react-router'
import { Icon } from '../../components/Icon'
import { BackButton, LinkButton, Notice, PageHead, QueryView } from '../../components/ui'
import { useUnsavedChanges } from '../../hooks/useUnsavedChanges'
import { invalidateBusinessData } from '../../services/queryClient'
import type { SyncConfiguration } from '../../types'
import { saveSyncConfiguration, useSyncConfiguration } from './api'

export function SyncEditPage() {
  const { id = '' } = useParams()
  return (
    <QueryView query={useSyncConfiguration(id)} backTo="/sync-management">
      {(configuration) => <SyncForm key={configuration.deviceId} configuration={configuration} />}
    </QueryView>
  )
}

interface Values { schedule?: string | null; isEnabled: boolean }

function SyncForm({ configuration }: { configuration: SyncConfiguration }) {
  const [form] = Form.useForm<Values>()
  const navigate = useNavigate()
  const { message } = App.useApp()
  const setDirty = useUnsavedChanges()
  const inactive = configuration.deviceStatus === 'Inactive'
  const detail = `/sync-management/${configuration.deviceId}`
  const save = useMutation({
    mutationFn: (values: Values) => saveSyncConfiguration(configuration.deviceId, {
      schedule: values.schedule?.trim() || null, isEnabled: values.isEnabled,
    }),
    onSuccess: async () => {
      setDirty(false)
      message.success('Đã lưu thành công')
      await invalidateBusinessData()
      navigate(detail)
    },
  })

  return (
    <>
      <PageHead title="Chỉnh sửa cấu hình đồng bộ" subtitle={configuration.deviceName} actions={<BackButton to={detail} />} />
      <Form
        form={form} className="panel" layout="vertical" disabled={save.isPending}
        initialValues={{ schedule: configuration.schedule, isEnabled: configuration.isEnabled }}
        onValuesChange={() => setDirty(true)} onFinish={(values) => save.mutate(values)}
      >
        <div className="formbody">
          {save.error && <Notice kind="error">{save.error.message}</Notice>}
          {inactive && <Notice kind="warning">Thiết bị đang ngừng áp dụng nên chưa thể bật lịch.</Notice>}
          <div className="formgrid">
            <Form.Item label="Thiết bị"><Input value={configuration.deviceName} readOnly /></Form.Item>
            <Form.Item label="Địa chỉ IP"><Input value={configuration.ipAddress} readOnly /></Form.Item>
            <Form.Item label="Cổng mạng"><Input value={configuration.port} readOnly /></Form.Item>
            <Form.Item
              name="schedule" label="Lịch chạy" dependencies={['isEnabled']}
              rules={[({ getFieldValue }) => ({
                required: getFieldValue('isEnabled'), whitespace: getFieldValue('isEnabled'), message: 'Cần nhập lịch chạy để bật đồng bộ',
              })]}
            >
              <Input maxLength={255} placeholder="Hằng ngày lúc 09:00" />
            </Form.Item>
            <Form.Item name="isEnabled" label="Trạng thái lịch">
              <Select options={[{ value: true, label: 'Đã bật', disabled: inactive }, { value: false, label: 'Tạm dừng' }]} />
            </Form.Item>
            <div className="notice spanall">Chỉ lưu cấu hình lịch chạy, không thực hiện đồng bộ.</div>
          </div>
        </div>
        <div className="formfooter">
          <LinkButton to={detail}>Hủy</LinkButton>
          <Button type="primary" htmlType="submit" icon={<Icon name="check" />} loading={save.isPending}>Lưu cấu hình</Button>
        </div>
      </Form>
    </>
  )
}
