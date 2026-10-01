const MAX = 8
const key = (viewer: string) => `cinematch.recentSearches.${viewer}`

/**
 * Lightweight per-device history, namespaced by viewer so accounts on a shared device stay separate.
 * No server table/analytics: nothing else needs it yet.
 */
export function readRecentSearches(viewer: string): string[] {
  try {
    const parsed: unknown = JSON.parse(localStorage.getItem(key(viewer)) ?? '[]')
    return Array.isArray(parsed) ? parsed.filter((v): v is string => typeof v === 'string').slice(0, MAX) : []
  } catch {
    return []
  }
}

export function addRecentSearch(viewer: string, query: string): string[] {
  const value = query.trim()
  if (value.length < 2) return readRecentSearches(viewer)
  const next = [value, ...readRecentSearches(viewer).filter((q) => q.toLocaleLowerCase('tr') !== value.toLocaleLowerCase('tr'))].slice(0, MAX)
  try {
    localStorage.setItem(key(viewer), JSON.stringify(next))
  } catch {
    // storage unavailable
  }
  return next
}

export function removeRecentSearch(viewer: string, query: string): string[] {
  const next = readRecentSearches(viewer).filter((q) => q !== query)
  try {
    localStorage.setItem(key(viewer), JSON.stringify(next))
  } catch {
    // storage unavailable
  }
  return next
}

/** Forgets this device's search history for one member (used when their account is deleted). */
export function clearRecentSearches(viewer: string) {
  try {
    localStorage.removeItem(key(viewer))
  } catch {
    // storage unavailable
  }
}
