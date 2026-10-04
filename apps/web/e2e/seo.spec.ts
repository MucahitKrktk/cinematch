import { expect, test } from '@playwright/test'
import { randomUUID } from 'node:crypto'
import { titleId } from './support'

/**
 * Search-engine and link-preview readiness through the real nginx + API. `request` does not run scripts, which is exactly
 * what a crawler or a chat app's link preview sees.
 */
test.describe('public pages for crawlers and link previews', () => {
  test('a film page carries its own head in the first response, built on the real app shell', async ({ request }) => {
    const id = await titleId(request, 'Interstellar')
    const response = await request.get(`/film/interstellar-${id}`)
    const html = await response.text()

    expect(response.status()).toBe(200)
    expect(response.headers()['content-type']).toContain('text/html')
    expect(html).toMatch(/<title>Interstellar \(\d{4}\) · CineMatch<\/title>/)
    expect(html).toContain(`<link rel="canonical" href="`)
    expect(html).toMatch(new RegExp(`<link rel="canonical" href="https?://[^"]+/film/interstellar-${id}" />`))
    for (const tag of ['og:title', 'og:description', 'og:image', 'og:url', 'og:type', 'og:locale', 'og:site_name', 'twitter:card', 'twitter:image', 'description']) {
      expect(html, tag).toMatch(new RegExp(`<meta (?:name|property)="${tag}" content="[^"]+"`))
    }
    expect(html).toContain('"@type":"Movie"')
    expect(html).toContain('<div id="root"></div>')
    expect(html).toMatch(/<script type="module"[^>]*src="\/assets\/index-[^"]+\.js"/) // the real built bundle, untouched
    expect(response.headers()['x-robots-tag']).toBeUndefined()
    expect(response.headers()['content-security-policy']).toContain("default-src 'self'")
  })

  test('old and non-canonical addresses redirect permanently to the canonical one', async ({ request }) => {
    const id = await titleId(request, 'Interstellar')
    for (const path of [`/movie/${id}`, `/film/wrong-slug-${id}`, `/film/${id}`, `/dizi/interstellar-${id}`]) {
      const response = await request.get(path, { maxRedirects: 0 })
      expect(response.status(), path).toBe(301)
      expect(response.headers().location, path).toBe(`/film/interstellar-${id}`)
    }
  })

  test('an unknown title is a real 404 that still loads the app and is not indexed', async ({ request }) => {
    for (const path of [`/film/nope-${randomUUID()}`, `/dizi/nope-${randomUUID()}`, `/movie/${randomUUID()}`, '/film/not-an-id']) {
      const response = await request.get(path, { maxRedirects: 0 })
      expect(response.status(), path).toBe(404)
      expect(response.headers()['x-robots-tag'], path).toContain('noindex')
      expect(await response.text()).toContain('<div id="root"></div>')
    }
  })

  test('robots.txt and the sitemaps are the real thing, not the app', async ({ request }) => {
    const id = await titleId(request, 'Interstellar')

    const robots = await request.get('/robots.txt')
    expect(robots.status()).toBe(200)
    expect(robots.headers()['content-type']).toContain('text/plain')
    expect(await robots.text()).toMatch(/User-agent: \*\nAllow: \/\n\nSitemap: https?:\/\/\S+\/sitemap\.xml/)

    const index = await request.get('/sitemap.xml')
    expect(index.status()).toBe(200)
    expect(index.headers()['content-type']).toContain('xml')
    const indexXml = await index.text()
    expect(indexXml).toContain('<sitemapindex')
    expect(indexXml).toContain('sitemap-films-1.xml')
    expect(indexXml).toContain('sitemap-series-1.xml')

    const films = await request.get('/sitemap-films-1.xml')
    expect(films.status()).toBe(200)
    expect(films.headers()['cache-control']).toContain('max-age=')
    expect(await films.text()).toContain(`/film/interstellar-${id}</loc>`)
    expect((await request.get('/sitemap-films-9999.xml')).status()).toBe(404)
  })

  test('only the pages meant for search are indexable; the API is never indexed', async ({ request }) => {
    for (const path of ['/', '/discover', '/trends', '/tonight', '/privacy', '/terms']) {
      expect((await request.get(path)).headers()['x-robots-tag'], path).toBeUndefined()
    }
    for (const path of ['/search?q=dune', '/discover?genre=dram', '/login', '/register', '/settings', '/swipe', '/library/watchlist', '/lists', '/no-such-page']) {
      expect((await request.get(path)).headers()['x-robots-tag'], path).toBe('noindex, follow')
    }
    for (const path of ['/api/v1/catalog?limit=1', '/api/v1/library', '/api/v1/media/00000000-0000-0000-0000-000000000000']) {
      expect((await request.get(path)).headers()['x-robots-tag'], path).toBe('noindex, nofollow')
    }
  })
})

test.describe('the app on the new addresses', () => {
  test('an old /movie link opens the title and becomes the canonical address in place', async ({ page, request }) => {
    const id = await titleId(request, 'Interstellar')
    await page.goto(`/movie/${id}`)

    await expect(page.getByRole('heading', { level: 1, name: /Interstellar/ })).toBeVisible()
    await expect(page).toHaveURL(new RegExp(`/film/interstellar-${id}$`))
    await expect(page).toHaveTitle(/^Interstellar \(\d{4}\) · CineMatch$/)
  })

  test('the canonical address opens the app, and cards link to canonical addresses', async ({ page, request }) => {
    const id = await titleId(request, 'Interstellar')
    await page.goto(`/film/interstellar-${id}`)
    await expect(page.getByRole('heading', { level: 1, name: /Interstellar/ })).toBeVisible()
    await expect(page).toHaveURL(new RegExp(`/film/interstellar-${id}$`))

    await page.goto('/discover')
    const titleLinks = page.locator('a[href^="/film/"], a[href^="/dizi/"]')
    await expect(titleLinks.first()).toBeVisible()
    const hrefs = await titleLinks.evaluateAll((links) => links.map((a) => a.getAttribute('href') ?? ''))
    expect(hrefs.length).toBeGreaterThan(5)
    for (const href of hrefs) expect(href).toMatch(/^\/(film|dizi)\/[a-z0-9-]*[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/)
    expect(await page.locator('a[href^="/movie/"]').count()).toBe(0)
  })
})
