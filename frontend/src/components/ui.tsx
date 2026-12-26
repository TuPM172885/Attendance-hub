import { Button, Spin } from 'antd'
import { useEffect, type ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import type { ApiError } from '../services/apiClient'
import { formatNumber } from '../utils/format'
import { statuses } from '../utils/status'
import { Icon, type IconName } from './Icon'

export function PageHead({ title, subtitle, actions }: { title: string; subtitle?: string; actions?: ReactNode }) {
  useEffect(() => { document.title = `${title} | Attendance Hub` }, [title])
  return (
    <div className="pagehead">
      <div>
        <h1>{title}</h1>
        {subtitle && <p>{subtitle}</p>}
      </div>
      {actions && <div className="actions">{actions}</div>}
    </div>
  )
}

/** A navigation button that is a real link: middle click and "open in new tab" work. */
export function LinkButton({ to, icon, children, primary, danger }: {
  to: string; icon?: IconName; children: ReactNode; primary?: boolean; danger?: boolean
}) {
  const navigate = useNavigate()
  return (
    <Button
      href={to} type={primary ? 'primary' : 'default'} danger={danger} icon={icon && <Icon name={icon} />}
      onClick={(event) => {
        if (event.ctrlKey || event.metaKey || event.shiftKey) return
        event.preventDefault()
        navigate(to)
      }}
    >
      {children}
    </Button>
  )
}

export const BackButton = ({ to }: { to: string }) => <LinkButton to={to}>Quay lại</LinkButton>

export function Stats({ items }: { items: { label: string; value: number | undefined; icon: IconName }[] }) {
  return (
    <div className="stats">
      {items.map(({ label, value, icon }) => (
        <div className="stat" key={label}>
          <div><span>{label}</span><b>{value === undefined ? '—' : formatNumber(value)}</b></div>
          <i><Icon name={icon} size={22} /></i>
        </div>
      ))}
    </div>
  )
}

export const Notice = ({ kind = '', children }: { kind?: '' | 'warning' | 'error'; children: ReactNode }) => (
  <div className={`notice ${kind}`} role={kind === 'error' ? 'alert' : undefined}>{children}</div>
)

export function Details({ items }: { items: Record<string, ReactNode> }) {
  return (
    <div className="detailgrid">
      {Object.entries(items).map(([label, value]) => <div key={label}><small>{label}</small><b>{value || '—'}</b></div>)}
    </div>
  )
}

export function Panel({ title, extra, children }: { title?: ReactNode; extra?: ReactNode; children: ReactNode }) {
  return (
    <section className="panel">
      {title && <div className="paneltop"><strong>{title}</strong>{extra}</div>}
      <div className="formbody">{children}</div>
    </section>
  )
}

export function StatusTag({ value }: { value: string }) {
  const [label, color] = statuses[value] ?? [value, 'gray']
  return <span className={`tag ${color}`}>{label}</span>
}

export const TextLink = ({ to, children }: { to: string; children: ReactNode }) => <Link className="link" to={to}>{children}</Link>

export function Empty({ title = 'Không có dữ liệu', subtitle = 'Thử thay đổi bộ lọc hoặc thêm dữ liệu mới.' }) {
  return <div className="empty"><Icon name="data" size={42} /><strong>{title}</strong><p>{subtitle}</p></div>
}

export function NotFound({ backTo = '/devices' }: { backTo?: string }) {
  return (
    <>
      <PageHead title="Không tìm thấy" subtitle="Bản ghi hoặc trang không tồn tại hoặc đã bị xóa." actions={<BackButton to={backTo} />} />
      <div className="panel"><Empty title="Không tìm thấy" subtitle="Quay lại danh sách để tiếp tục." /></div>
    </>
  )
}

interface QueryState<T> { data: T | undefined; error: Error | null; refetch: () => unknown }

/** Loading, not-found and error states shared by every page that loads one record. */
export function QueryView<T>({ query, backTo, children }: { query: QueryState<T>; backTo: string; children: (data: T) => ReactNode }) {
  if (query.data !== undefined) return children(query.data)
  if (query.error) {
    if ((query.error as ApiError).status === 404) return <NotFound backTo={backTo} />
    return (
      <>
        <PageHead title="Không tải được dữ liệu" actions={<BackButton to={backTo} />} />
        <Notice kind="error">{query.error.message}</Notice>
        <Button onClick={() => query.refetch()}>Thử lại</Button>
      </>
    )
  }
  return <div className="loading"><Spin /></div>
}
