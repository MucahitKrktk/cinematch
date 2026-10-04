const MAX_SLUG_LENGTH = 60
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const GUID_LENGTH = 36
const OWN_LETTERS: Readonly<Record<string, string>> = { ı: 'i', ß: 'ss', æ: 'ae', œ: 'oe', ø: 'o', đ: 'd', ł: 'l' }
const APOSTROPHES = new Set(["'", '’', '‘', 'ʼ', '`'])

/**
 * Lowercase ASCII slug for public URLs, the same rules as the API's SeoSlug (the vectors in mediaPath.test.ts are shared):
 * Turkish letters become plain Latin (ç→c, ğ→g, ı→i, ö→o, ş→s, ü→u), other accents drop, apostrophes vanish, anything else
 * is one hyphen. No Latin letters at all gives "". The server redirects a URL whose slug differs from its own, so this
 * only has to be right, not authoritative.
 */
export function slugify(text: string | null | undefined): string {
  if (!text?.trim()) return ''
  let slug = ''
  let pendingSeparator = false
  for (const raw of text.normalize('NFD')) {
    if (/\p{Mn}/u.test(raw)) continue
    const ch = raw.toLowerCase()
    const mapped = OWN_LETTERS[ch] ?? (/^[a-z0-9]$/.test(ch) ? ch : null)
    if (mapped === null) {
      if (!APOSTROPHES.has(ch)) pendingSeparator = true
      continue
    }
    if (pendingSeparator && slug) slug += '-'
    pendingSeparator = false
    slug += mapped
  }
  return truncate(slug)
}

function truncate(slug: string) {
  if (slug.length <= MAX_SLUG_LENGTH) return slug
  let cut = slug.slice(0, MAX_SLUG_LENGTH)
  if (slug[MAX_SLUG_LENGTH] !== '-') {
    const boundary = cut.lastIndexOf('-')
    if (boundary >= MAX_SLUG_LENGTH / 2) cut = cut.slice(0, boundary)
  }
  return cut.replace(/-+$/, '')
}

/** The canonical public address of a film or series: /film/{slug}-{id} or /dizi/{slug}-{id} (just the id when there is no slug). */
export function mediaPath(media: { id: string; type: 'Movie' | 'TvShow'; title: string }) {
  const slug = slugify(media.title)
  return `/${media.type === 'TvShow' ? 'dizi' : 'film'}/${slug ? `${slug}-` : ''}${media.id}`
}

/**
 * The id in a "{slug}-{id}" path segment (or an old "/movie/{id}" one). Anything that is not an id is returned as it is, so the
 * detail request answers it with the same 404 an unknown id always got.
 */
export function mediaIdFromSegment(segment: string | undefined): string {
  if (!segment) return ''
  if (segment.length < GUID_LENGTH) return segment
  const tail = segment.slice(-GUID_LENGTH)
  const hyphenated = segment.length === GUID_LENGTH || segment[segment.length - GUID_LENGTH - 1] === '-'
  return GUID.test(tail) && hyphenated ? tail.toLowerCase() : segment
}
