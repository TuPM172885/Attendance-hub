import dayjs from 'dayjs'

const timeZone = 'Asia/Ho_Chi_Minh'
const dateFormat = new Intl.DateTimeFormat('vi-VN', { timeZone, day: '2-digit', month: '2-digit', year: 'numeric' })
const timeFormat = new Intl.DateTimeFormat('vi-VN', { timeZone, hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23' })
const isoDateFormat = new Intl.DateTimeFormat('sv-SE', { timeZone })

type Instant = string | null | undefined

export const formatDate = (value: Instant) => (value ? dateFormat.format(new Date(value)) : '—')
export const formatTime = (value: Instant) => (value ? timeFormat.format(new Date(value)) : '—')
export const formatDateTime = (value: Instant) => (value ? `${formatDate(value)} ${formatTime(value)}` : '—')
export const formatNumber = (value: number) => value.toLocaleString('vi-VN')

/** A calendar date the API already converted (YYYY-MM-DD); no time zone shift may be applied. */
export const formatCalendarDate = (value: Instant) => (value ? dayjs(value).format('DD/MM/YYYY') : '—')

/** Today in Vietnam as YYYY-MM-DD, whatever the browser's time zone. */
export const todayInVietnam = () => isoDateFormat.format(new Date())

export const codeLabel = (code: string | null, name: string | null) => (code ? `[${code}] ${name}` : '—')
