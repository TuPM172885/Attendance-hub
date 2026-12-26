import { useMutation } from '@tanstack/react-query'
import { App, Button } from 'antd'
import { useNavigate, useParams } from 'react-router'
import { Icon } from '../../components/Icon'
import { BackButton, Details, LinkButton, Notice, PageHead, QueryView, StatusTag } from '../../components/ui'
import type { ApiError } from '../../services/apiClient'
import { invalidateBusinessData, queryClient } from '../../services/queryClient'
import type { Device } from '../../types'
import { deleteDevice, useDevice, useDeviceUsage } from './api'

export function DeviceDeletePage() {
  const { id = '' } = useParams()
  return <QueryView query={useDevice(id)} backTo="/devices">{(device) => <DeviceDelete device={device} />}</QueryView>
}

function DeviceDelete({ device }: { device: Device }) {
  const navigate = useNavigate()
  const { message } = App.useApp()
  const usage = useDeviceUsage(device.id)
  const remove = useMutation({
    mutationFn: () => deleteDevice(device.id),
    onSuccess: () => {
      message.success('Đã xóa thiết bị')
      navigate('/devices', { replace: true })
      queryClient.removeQueries({ queryKey: ['devices', 'detail', String(device.id)] })
      return invalidateBusinessData()
    },
  })
  const locked = (usage.data && usage.data.records + usage.data.histories > 0) || (remove.error as ApiError | null)?.code === 'DEVICE_IN_USE'
  const back = `/devices/${device.id}`

  return (
    <>
      <PageHead title="Xóa thiết bị" subtitle="Xác nhận trước khi thực hiện thao tác." actions={<BackButton to={back} />} />
      <div className="panel">
        <div className="formbody">
          {locked
            ? <Notice kind="warning">Thiết bị đã có dữ liệu hoặc lịch sử đồng bộ. Không thể xóa. Hãy ngừng áp dụng thay thế.</Notice>
            : <Notice kind="error">Thiết bị và cấu hình đồng bộ chưa sử dụng sẽ bị xóa. Không thể hoàn tác.</Notice>}
          {!locked && remove.error && <Notice kind="error">{remove.error.message}</Notice>}
          <Details items={{
            'Số máy': device.deviceNumber,
            'Tên thiết bị': device.deviceName,
            'Địa chỉ IP': device.ipAddress,
            'Trạng thái': <StatusTag value={device.status} />,
          }} />
        </div>
        <div className="formfooter">
          <LinkButton to={back}>Hủy</LinkButton>
          {locked
            ? <LinkButton to={`${back}/edit`} icon="edit" primary>Chỉnh sửa trạng thái</LinkButton>
            : (
              <Button danger type="primary" icon={<Icon name="trash" />} disabled={usage.isPending} loading={remove.isPending} onClick={() => remove.mutate()}>
                Xác nhận xóa
              </Button>
            )}
        </div>
      </div>
    </>
  )
}
