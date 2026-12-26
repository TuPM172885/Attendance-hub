const octet = '(0|[1-9]\\d?|1\\d\\d|2[0-4]\\d|25[0-5])'
const ipv4 = new RegExp(`^${octet}(\\.${octet}){3}$`)

/** Early feedback only, the API has the final say. Host addresses only: no CIDR suffix, zone or brackets. */
export function isIpAddress(value: string) {
  const text = value.trim()
  if (!text.includes(':')) return ipv4.test(text)
  if (!/^[0-9a-f:.]+$/i.test(text)) return false
  try { return Boolean(new URL(`http://[${text}]/`)) } catch { return false }
}
