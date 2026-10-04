import { expect, test } from '@playwright/test'
import { createMember, expectAccessible, expectNoHorizontalOverflow, signIn, titleId } from './support'

const WIDTHS = [
  { name: 'phone 390', width: 390, height: 844 },
  { name: 'tablet 1024', width: 1024, height: 768 },
  { name: 'desktop 1536', width: 1536, height: 960 },
] as const

test.describe('responsive layout and accessibility', () => {
  test('production security headers are served by the web proxy', async ({ request }) => {
    const response = await request.get('/')
    const headers = response.headers()
    expect(headers['x-content-type-options']).toBe('nosniff')
    expect(headers['x-frame-options']).toBe('DENY')
    expect(headers['referrer-policy']).toBe('strict-origin-when-cross-origin')
    expect(headers['content-security-policy']).toContain("default-src 'self'")
    expect(headers['content-security-policy']).toContain("frame-ancestors 'none'")
    expect(headers['server']).not.toMatch(/\d/) // no nginx version
    expect(headers['strict-transport-security']).toBeUndefined() // plain HTTP hop: HSTS only when the outer proxy says https

    const behindTls = await request.get('/', { headers: { 'X-Forwarded-Proto': 'https' } })
    expect(behindTls.headers()['strict-transport-security']).toContain('max-age=')
  })

  test('no page is wider than the viewport at 390, 1024 and 1536', async ({ page, request }) => {
    const member = await createMember(request)
    const dune = await titleId(request, 'Dune')
    await signIn(page, member)
    await expect(page).toHaveURL('/')

    for (const size of WIDTHS) {
      await page.setViewportSize({ width: size.width, height: size.height })
      for (const path of ['/', '/discover', `/movie/${dune}`, '/library/watchlist', '/lists', '/profile', '/settings', '/trends']) {
        await page.goto(path)
        await page.waitForLoadState('networkidle')
        await expectNoHorizontalOverflow(page, `${path} at ${size.name}`)
      }
    }
  })

  test('key pages have no serious or critical accessibility violations (axe, WCAG 2.1 A/AA)', async ({ page, request }) => {
    const dune = await titleId(request, 'Dune')
    const member = await createMember(request)

    // public pages, as a guest
    await page.setViewportSize({ width: 1024, height: 768 })
    for (const [path, ready] of [
      ['/login', 'input[type=email]'],
      ['/register', 'input[type=email]'],
      ['/discover', 'a[href^="/film/"], a[href^="/dizi/"]'],
      [`/movie/${dune}`, '#detail-audience'],
      ['/privacy', 'h1'],
    ] as const) {
      await page.goto(path)
      await page.locator(ready).first().waitFor()
      await page.waitForLoadState('networkidle')
      await expectAccessible(page, `${path} (guest)`)
    }

    // signed-in pages
    await signIn(page, member)
    await expect(page).toHaveURL('/')
    for (const [path, ready] of [
      ['/', 'a[href^="/film/"], a[href^="/dizi/"]'],
      ['/library/watchlist', 'h1'],
      ['/lists', 'h1'],
      ['/profile', 'h1'],
      ['/settings', 'h1'],
    ] as const) {
      await page.goto(path)
      await page.locator(ready).first().waitFor()
      await page.waitForLoadState('networkidle')
      await expectAccessible(page, `${path} (member)`)
    }

    // the same detail page on a phone, and with a dialog open
    await page.setViewportSize({ width: 390, height: 844 })
    await page.goto(`/movie/${dune}`)
    await page.locator('#detail-audience').waitFor()
    await page.waitForLoadState('networkidle')
    await expectAccessible(page, 'detail at 390')
    await page.getByRole('button', { name: 'Yorum yaz' }).first().click()
    await expect(page.getByRole('dialog', { name: 'Yorum yaz' })).toBeVisible()
    await expectAccessible(page, 'review dialog at 390')
  })
})
