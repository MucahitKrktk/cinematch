const probeOrigin = 'https://cinematch.invalid'

/** Control characters (stripped by URL parsers) and backslashes (read as "/" by browsers). */
const isUnsafeChar = (c: string) => c.charCodeAt(0) < 0x20 || c.charCodeAt(0) === 0x7f || c === '\\'

/**
 * Only same-app paths are accepted, preventing open redirects via ?returnTo=. The value is resolved the way the
 * browser would (URL parsing drops tabs/newlines, so "/\t/evil.com" means "//evil.com") and must stay on our origin.
 */
export function safeReturnTo(value: string | null | undefined, fallback = '/'): string {
  if (!value || !value.startsWith('/') || [...value].some(isUnsafeChar)) return fallback
  try {
    const url = new URL(value, probeOrigin)
    return url.origin === probeOrigin ? url.pathname + url.search + url.hash : fallback
  } catch {
    return fallback
  }
}

/** Taste onboarding that continues to `returnTo` (already validated or a current in-app location) afterwards. */
export function onboardingPathFor(returnTo: string | null | undefined) {
  const target = safeReturnTo(returnTo)
  return target === '/' ? '/onboarding' : `/onboarding?returnTo=${encodeURIComponent(target)}`
}

export function loginPathFor(returnTo: string) {
  return returnTo === '/' ? '/login' : `/login?returnTo=${encodeURIComponent(returnTo)}`
}

/**
 * Where a guest on a protected page is sent. Someone who has just signed out goes straight to the login screen: the page they
 * left is not somewhere to come back to. Everyone else (expired session, plain guest) returns to where they were heading.
 */
export function loginRedirectFor(session: { status: string; reason?: string }, currentPath: string) {
  return session.status === 'anonymous' && session.reason === 'signed-out' ? '/login' : loginPathFor(currentPath)
}
