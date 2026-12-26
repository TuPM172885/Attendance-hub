import { Link, NavLink, Outlet, ScrollRestoration, useLocation } from 'react-router'
import { Icon, type IconName } from '../components/Icon'

const menus: [string, string, IconName][] = [
  ['/devices', 'Quản lý thiết bị chấm công', 'device'],
  ['/sync-management', 'Quản lý đồng bộ', 'sync'],
  ['/manual-sync', 'Đồng bộ thủ công', 'clock'],
  ['/sync-history', 'Lịch sử đồng bộ', 'history'],
  ['/attendance-records', 'Dữ liệu chấm vân tay', 'finger'],
]

export function AppLayout() {
  const { pathname } = useLocation()
  const current = menus.find(([path]) => pathname === path || pathname.startsWith(`${path}/`))
  return (
    <>
      <aside className="aside">
        <div className="brand">
          <div className="brandmark"><Icon name="finger" size={27} /></div>
          <div><strong>Attendance Hub</strong><small>Quản lý thời gian</small></div>
        </div>
        <div className="navlabel">NGHIỆP VỤ</div>
        <nav className="navlist">
          {menus.map(([path, label, icon]) => (
            <NavLink key={path} to={path} className="nav"><Icon name={icon} size={18} />{label}</NavLink>
          ))}
        </nav>
        <div className="sidebarfoot">Phiên bản MVP · Môi trường local</div>
      </aside>
      <main className="main">
        <header className="top">
          <div className="crumb">
            <Link to="/devices" aria-label="Trang chủ"><Icon name="home" size={17} /></Link>
            <Icon name="chev" size={13} />
            <span>{current?.[1] ?? 'Không tìm thấy'}</span>
          </div>
          <div className="topright">
            <span className="demo">MÔI TRƯỜNG DEMO</span>
            <span className="hint">Quản trị viên</span>
            <div className="avatar">AD</div>
          </div>
        </header>
        <div className="content"><Outlet /></div>
      </main>
      <ScrollRestoration />
    </>
  )
}
