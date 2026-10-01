import AxeBuilder from '@axe-core/playwright'
import { expect, type APIRequestContext, type Page } from '@playwright/test'

export const PASSWORD = 'Passw0rd!x'

export interface Member {
  email: string
  password: string
  displayName: string
  id: string
  accessToken: string
}

const unique = () => `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 7)}`

/** A fresh member created through the API (fast), optionally past onboarding. Real endpoints, real database. */
export async function createMember(request: APIRequestContext, options: { displayName?: string; onboarded?: boolean } = {}): Promise<Member> {
  const email = `e2e-${unique()}@example.com`
  const displayName = options.displayName ?? 'E2E Üye'
  const response = await request.post('/api/v1/auth/register', { data: { email, displayName, password: PASSWORD } })
  expect(response.status(), 'register').toBe(200)
  const body = (await response.json()) as { accessToken: string; user: { id: string } }
  if (options.onboarded ?? true) {
    const done = await request.post('/api/v1/onboarding/complete', { data: { selections: [] }, headers: { Authorization: `Bearer ${body.accessToken}` } })
    expect(done.status(), 'onboarding').toBe(200)
  }
  return { email, password: PASSWORD, displayName, id: body.user.id, accessToken: body.accessToken }
}

/** Signs in through the login form, like a person would. */
export async function signIn(page: Page, member: Pick<Member, 'email' | 'password'>) {
  await page.goto('/login')
  await page.getByLabel('E-posta').fill(member.email)
  await page.getByLabel('Şifre', { exact: true }).fill(member.password)
  await page.getByRole('button', { name: 'Giriş yap' }).click()
  // Wait for the session to exist before the caller navigates away (a reload would otherwise cancel the sign-in).
  await page.waitForURL((url) => !url.pathname.startsWith('/login'))
}

export async function signOutViaMenu(page: Page) {
  await page.locator('[aria-haspopup="menu"]').click()
  await page.getByRole('menuitem', { name: 'Çıkış yap' }).click()
  await page.waitForURL(/\/login$/) // the server-side sign-out has finished (navigating away earlier would cancel it)
}

/** The id of a catalog title (the built-in catalog the stack seeds), found by title through the public API. */
export async function titleId(request: APIRequestContext, title: string): Promise<string> {
  const response = await request.get(`/api/v1/search?q=${encodeURIComponent(title)}&limit=10`)
  expect(response.status(), 'search').toBe(200)
  const body = (await response.json()) as { media: { media: { id: string; title: string } }[] }
  const found = body.media.map((m) => m.media).find((m) => m.title === title)
  if (!found) throw new Error(`title "${title}" is not in the catalog`)
  return found.id
}

export const api = (member: Pick<Member, 'accessToken'>) => ({ headers: { Authorization: `Bearer ${member.accessToken}` } })

/** Fails on serious/critical accessibility violations (WCAG 2.0/2.1 A and AA); lesser findings are attached to the report. */
export async function expectAccessible(page: Page, what: string, options: { exclude?: string[] } = {}) {
  let builder = new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
  for (const selector of options.exclude ?? []) builder = builder.exclude(selector)
  const { violations, passes } = await builder.analyze()
  expect(passes.length, `${what}: axe did not evaluate any rules`).toBeGreaterThan(10) // guards against a vacuous pass
  const blocking = violations.filter((v) => v.impact === 'serious' || v.impact === 'critical')
  const summary = blocking.map((v) => `${v.id} (${v.impact}): ${v.nodes.length} node(s), e.g. ${v.nodes[0]?.target.join(' ')} — ${v.help}`)
  expect(summary, `${what}: serious/critical accessibility violations`).toEqual([])
}

export async function expectNoHorizontalOverflow(page: Page, what: string) {
  const { scroll, inner } = await page.evaluate(() => ({ scroll: document.documentElement.scrollWidth, inner: window.innerWidth }))
  expect(scroll, `${what}: page is wider than the viewport`).toBeLessThanOrEqual(inner)
}
