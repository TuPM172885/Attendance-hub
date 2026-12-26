import { describe, expect, it } from 'vitest'
import { formatCalendarDate, formatDate, formatDateTime, formatTime } from './format'
import { isIpAddress } from './validation'

describe('format', () => {
  it('shows instants in Vietnam time', () => {
    expect(formatDateTime('2026-12-24T17:00:00Z')).toBe('25/12/2026 00:00:00')
    expect(formatDate('2026-12-24T16:59:59Z')).toBe('24/12/2026')
    expect(formatTime('2026-12-24T16:59:59Z')).toBe('23:59:59')
  })

  it('does not shift calendar dates and marks missing values', () => {
    expect(formatCalendarDate('2026-12-25')).toBe('25/12/2026')
    expect(formatDateTime(null)).toBe('—')
  })
})

describe('isIpAddress', () => {
  it.each(['192.168.1.10', '0.0.0.0', '255.255.255.255', '::1', '2001:db8::1', ' 10.0.0.1 '])('accepts %s', (ip) => expect(isIpAddress(ip)).toBe(true))
  it.each(['', '1', '192.168.1', '192.168.1.256', '192.168.01.1', '10.0.0.0/8', 'fe80::1%eth0', '[::1]', '1::2::3', 'host'])('rejects %s', (ip) =>
    expect(isIpAddress(ip)).toBe(false))
})
