import { Button, Checkbox, Pagination, Popover, Table } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { useEffect, useState, type ReactNode } from 'react'
import { PAGE_SIZES, type ListParams } from '../hooks/useListParams'
import type { PagedResult } from '../types'
import { formatNumber } from '../utils/format'
import { Icon } from './Icon'
import { Empty, Notice } from './ui'

export interface Column<T> {
  key: string
  title: string
  render: (row: T) => ReactNode
  /** API sort key; omit for columns that cannot be sorted. */
  sortKey?: string
}

const COLUMN_STORAGE_KEY = 'attendance-hub-columns'

function readHidden(): Record<string, string[]> {
  try { return JSON.parse(localStorage.getItem(COLUMN_STORAGE_KEY) ?? '{}') ?? {} } catch { return {} }
}

/** Hidden columns are a harmless per-browser preference, the only thing kept in LocalStorage. */
function useHiddenColumns(tableKey: string) {
  const [hidden, setHidden] = useState<string[]>(() => {
    const saved = readHidden()[tableKey]
    return Array.isArray(saved) ? saved : []
  })
  const update = (next: string[]) => {
    setHidden(next)
    try { localStorage.setItem(COLUMN_STORAGE_KEY, JSON.stringify({ ...readHidden(), [tableKey]: next })) } catch { /* storage unavailable */ }
  }
  return [hidden, update] as const
}

interface Props<T> {
  tableKey: string
  heading: string
  columns: Column<T>[]
  rowKey: (row: T) => string | number
  toolbar?: ReactNode
  filters?: ReactNode
  emptyTitle?: string
  emptySubtitle?: string
  /** Server-side list: result of the list query plus the URL state that drives it. */
  list?: { query: { data?: PagedResult<T>; error: Error | null; isFetching: boolean; refetch: () => unknown }; params: ListParams }
  /** Fixed rows (previews): paged in the browser, no sorting. */
  rows?: T[]
  count?: number
  loading?: boolean
}

export function DataTable<T extends object>(props: Props<T>) {
  const { tableKey, heading, columns, rowKey, toolbar, filters, emptyTitle, emptySubtitle, list, rows, loading } = props
  const [hidden, setHidden] = useHiddenColumns(tableKey)
  const optional = columns.filter((column) => column.key !== 'actions')
  const data = list?.query.data
  const params = list?.params
  const total = props.count ?? data?.totalRecords ?? rows?.length ?? 0

  // Deleting the last row of the last page, or an old link, must not strand the user on an empty page.
  const lastPage = Math.max(1, data?.totalPages ?? Infinity)
  const { page, setPage } = params ?? {}
  useEffect(() => {
    if (page && setPage && page > lastPage) setPage(lastPage, undefined, true)
  }, [page, lastPage, setPage])

  const tableColumns: ColumnsType<T> = columns.filter((column) => !hidden.includes(column.key)).map((column) => ({
    key: column.sortKey ?? column.key,
    title: column.title,
    render: (_, row) => column.render(row),
    sorter: Boolean(list && column.sortKey),
    sortOrder: column.sortKey && params?.sort === column.sortKey ? (params.direction === 'desc' ? 'descend' : 'ascend') : null,
  }))

  return (
    <section className="panel">
      <div className="paneltop">
        <div className="tabletitle"><strong>{heading}</strong><span className="count">{formatNumber(total)}</span></div>
        <div className="actions">
          {toolbar}
          <Popover
            trigger="click" placement="bottomRight"
            content={(
              <Checkbox.Group
                style={{ display: 'grid', gap: 6 }}
                value={optional.filter((column) => !hidden.includes(column.key)).map((column) => column.key)}
                options={optional.map((column) => ({ value: column.key, label: column.title }))}
                onChange={(visible) => setHidden(optional.filter((column) => !visible.includes(column.key)).map((column) => column.key))}
              />
            )}
          >
            <Button icon={<Icon name="columns" />}>
              {`Cột (${optional.filter((column) => !hidden.includes(column.key)).length}/${optional.length})`}
            </Button>
          </Popover>
        </div>
      </div>
      {filters}
      {list?.query.error && (
        <div style={{ padding: '16px 18px 0' }}>
          <Notice kind="error">
            {list.query.error.message} <Button size="small" onClick={() => list.query.refetch()}>Thử lại</Button>
          </Notice>
        </div>
      )}
      <Table<T>
        size="middle"
        columns={tableColumns}
        dataSource={list?.query.error ? [] : data?.items ?? rows ?? []}
        rowKey={rowKey}
        pagination={rows ? { pageSize: 100, hideOnSinglePage: true, showSizeChanger: false } : false}
        loading={loading ?? list?.query.isFetching ?? false}
        scroll={{ x: 'max-content', y: '65vh' }}
        showSorterTooltip={false}
        locale={{ emptyText: <Empty title={emptyTitle} subtitle={emptySubtitle} /> }}
        onChange={(_pagination, _filters, sorter) => {
          const active = Array.isArray(sorter) ? sorter[0] : sorter
          params?.setSort(active.order ? String(active.columnKey) : undefined, active.order === 'descend' ? 'desc' : 'asc')
        }}
      />
      {params && (
        <div className="pagination">
          <Pagination
            align="end" size="small" current={params.page} pageSize={params.size} total={total}
            showSizeChanger pageSizeOptions={PAGE_SIZES} showTotal={(value) => `${formatNumber(value)} bản ghi`}
            onChange={(nextPage, nextSize) => params.setPage(nextPage, nextSize)}
          />
        </div>
      )}
    </section>
  )
}
