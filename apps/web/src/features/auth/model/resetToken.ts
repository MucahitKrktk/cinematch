/** The reset link carries its secret in the URL fragment (`/reset-password#token=…`), which browsers never send to a server. */
export function readResetToken(hash: string): string | null {
  const match = /(?:^#|&)token=([^&]+)/.exec(hash)
  if (!match?.[1]) return null
  try {
    return decodeURIComponent(match[1])
  } catch {
    return null
  }
}
