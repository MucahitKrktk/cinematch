const relative = new Intl.RelativeTimeFormat('tr', { numeric: 'auto' })

/** "az önce", "35 dakika önce", "3 saat önce", "dün", "5 gün önce". */
export function timeAgo(isoUtc: string, now = Date.now()): string {
  const minutes = Math.max(0, Math.round((now - Date.parse(isoUtc)) / 60_000))
  if (minutes < 1) return 'az önce'
  if (minutes < 60) return relative.format(-minutes, 'minute')
  const hours = Math.round(minutes / 60)
  if (hours < 24) return relative.format(-hours, 'hour')
  return relative.format(-Math.round(hours / 24), 'day')
}
