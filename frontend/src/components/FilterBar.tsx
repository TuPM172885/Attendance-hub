import { Button, DatePicker, Form, Input, Select } from 'antd'
import dayjs, { type Dayjs } from 'dayjs'
import type { Filters, ListParams } from '../hooks/useListParams'
import { Icon } from './Icon'

export interface FilterField {
  name: string
  label: string
  type?: 'text' | 'date' | 'select'
  placeholder?: string
  options?: { value: string; label: string }[]
  loading?: boolean
}

const asDate = (value: string | undefined) => {
  const date = value ? dayjs(value) : undefined
  return date?.isValid() ? date : undefined
}

export function FilterBar({ fields, params }: { fields: FilterField[]; params: ListParams }) {
  const initial = Object.fromEntries(fields.map(({ name, type }) =>
    [name, type === 'date' ? asDate(params.filters[name]) : params.filters[name]]))

  const submit = (values: Record<string, string | Dayjs | undefined>) => {
    const filters: Filters = {}
    for (const [name, value] of Object.entries(values)) {
      if (value) filters[name] = typeof value === 'string' ? value : value.format('YYYY-MM-DD')
    }
    params.applyFilters(filters)
  }

  // Remounting on URL changes keeps the inputs in step with back/forward and reset.
  return (
    <Form key={JSON.stringify(params.filters)} className="filters" layout="vertical" initialValues={initial} onFinish={submit}>
      {fields.map(({ name, label, type = 'text', placeholder, options, loading }) => (
        <Form.Item
          key={name} name={name} label={label}
          dependencies={name === 'toDate' ? ['fromDate'] : undefined}
          rules={name === 'toDate' ? [({ getFieldValue }) => ({
            validator: (_, value?: Dayjs) => {
              const from: Dayjs | undefined = getFieldValue('fromDate')
              return value && from && value.isBefore(from, 'day')
                ? Promise.reject(new Error('Đến ngày phải sau từ ngày')) : Promise.resolve()
            },
          })] : undefined}
        >
          {type === 'select'
            ? <Select allowClear placeholder="Tất cả" options={options} loading={loading} showSearch={{ optionFilterProp: 'label' }} />
            : type === 'date'
              ? <DatePicker format="DD/MM/YYYY" placeholder="Chọn ngày" />
              : <Input allowClear placeholder={placeholder} maxLength={255} />}
        </Form.Item>
      ))}
      <div className="searchactions">
        <Button icon={<Icon name="reset" />} onClick={params.reset}>Đặt lại</Button>
        <Button type="primary" htmlType="submit" icon={<Icon name="search" />}>Tìm kiếm</Button>
      </div>
    </Form>
  )
}
