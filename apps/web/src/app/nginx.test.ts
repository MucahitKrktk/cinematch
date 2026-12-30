import { describe, expect, it } from 'vitest'
import { routes } from '@/shared/config/routes'
import nginx from '../../nginx.conf.template?raw'

/** The X-Robots-Tag nginx would send for a request URI, evaluated from the template's own `map` (regexes in order, then default). */
function robotsTag(uri: string) {
  const body = /map \$request_uri \$robots_tag \{([\s\S]*?)\n\}/.exec(nginx)?.[1]
  expect(body, 'the robots map is missing').toBeDefined()
  const rules = [...(body ?? '').matchAll(/^\s*(default|~\S+)\s+"([^"]*)";/gm)].map((m) => ({ pattern: m[1] ?? '', value: m[2] ?? '' }))
  for (const { pattern, value } of rules) {
    if (pattern !== 'default' && new RegExp(pattern.slice(1)).test(uri)) return value
  }
  return rules.find((r) => r.pattern === 'default')?.value
}

/** The text of one `location … { … }` block. */
function location(header: string) {
  const start = nginx.indexOf(`location ${header} {`)
  expect(start, `location ${header} is missing`).toBeGreaterThan(-1)
  return nginx.slice(start, nginx.indexOf('\n  }', start))
}

const locationPattern = (header: string) => new RegExp(header.replace(/^~ /, ''))

describe('what search engines may index (nginx)', () => {
  it.each(['/', '/?utm_source=newsletter', '/discover', '/discover/', '/trends', '/tonight', '/privacy', '/terms', '/terms?ref=footer'])(
    '%s is indexable (no X-Robots-Tag)',
    (uri) => expect(robotsTag(uri)).toBe(''),
  )

  it.each([
    '/search',
    '/search?q=dune',
    '/discover?genre=korku',
    '/discover?type=tv&sort=popular',
    '/discover?person=287',
    '/trends?scope=week',
    '/tonight?step=2',
    '/index.html',
    '/something-that-does-not-exist',
    '/privacy/extra',
  ])('%s is noindex', (uri) => expect(robotsTag(uri)).toBe('noindex, follow'))

  it('keeps every private, auth and helper route of the app out of the index', () => {
    const paths = [
      routes.login, routes.register, routes.forgotPassword, routes.resetPassword, routes.onboarding, routes.settings,
      routes.profile, routes.swipe, routes.lists, routes.list('abc'), routes.following, routes.user('abc'), routes.watched,
      routes.watchlist, routes.loved, routes.taste, routes.notifications, routes.search, routes.searchFor('dune'),
      routes.personTitles('287'), routes.discoverBy({ mood: 'cosy' }),
    ]
    for (const path of paths) expect(robotsTag(path), path).toBe('noindex, follow')
  })

  it('applies the policy to the document the SPA fallback serves', () => {
    expect(location('= /index.html')).toContain('add_header X-Robots-Tag $robots_tag always;')
  })
})

describe('what nginx hands to the API (nginx)', () => {
  const titlePages = locationPattern('~ ^/(film|dizi|movie)/')

  it.each(['/film/interstellar-0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30', '/dizi/shogun-1', '/movie/0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30'])(
    '%s is built by the API',
    (path) => {
      expect(titlePages.test(path)).toBe(true)
      expect(location('~ ^/(film|dizi|movie)/')).toContain('include /etc/nginx/snippets/proxy-api.conf;')
    },
  )

  it.each(['/filmler', '/dizilerim', '/api/film/1', '/library/film/1', '/discover', '/film'])('%s is not', (path) =>
    expect(titlePages.test(path)).toBe(false),
  )

  it('falls back to the plain app, marked noindex, if the API cannot be reached', () => {
    expect(location('~ ^/(film|dizi|movie)/')).toContain('error_page 502 504 = @app_shell;')
    const shell = location('@app_shell')
    expect(shell).toContain('rewrite ^ /index.html break;')
    expect(shell).toContain('add_header X-Robots-Tag "noindex, nofollow" always;')
    expect(shell).toContain('include /etc/nginx/snippets/security-headers.conf;')
  })

  it('serves robots.txt and every sitemap from the API, never from the SPA fallback', () => {
    for (const header of ['= /robots.txt', '= /sitemap.xml', '~ ^/sitemap-[a-z0-9-]+\\.xml$']) {
      expect(location(header), header).toContain('include /etc/nginx/snippets/proxy-api.conf;')
    }
    const sitemaps = locationPattern('~ ^/sitemap-[a-z0-9-]+\\.xml$')
    for (const path of ['/sitemap-pages.xml', '/sitemap-films-1.xml', '/sitemap-series-12.xml']) expect(sitemaps.test(path)).toBe(true)
    expect(sitemaps.test('/sitemap.xml')).toBe(false)
  })

  it('forwards the same way everywhere, through the one shared snippet', () => {
    expect(nginx.match(/proxy_pass/g)).toBeNull() // only the snippet talks to the API
    expect(nginx.match(/include \/etc\/nginx\/snippets\/proxy-api\.conf;/g)).toHaveLength(5) // /api/, the title pages, robots.txt, sitemap.xml and the sitemap files
  })
})
