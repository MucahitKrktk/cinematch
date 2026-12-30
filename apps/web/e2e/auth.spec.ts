import { expect, test } from '@playwright/test'
import { createMember, PASSWORD, signIn, signOutViaMenu } from './support'

test.describe('account lifecycle', () => {
  test('register → onboarding → home, sign out lands directly on /login, sign in again', async ({ page }) => {
    const email = `e2e-reg-${Date.now().toString(36)}@example.com`

    await page.goto('/register')
    await page.getByLabel('Adın').fill('Kayıt Deneme')
    await page.getByLabel('E-posta').fill(email)
    await page.getByLabel('Şifre', { exact: true }).fill(PASSWORD)
    await page.getByRole('button', { name: 'Hesap oluştur' }).click()

    // A new account must finish taste onboarding before the app: pick titles, continue, finish.
    await expect(page).toHaveURL(/\/onboarding/)
    await expect(page.getByRole('heading', { name: /izlediklerini seç/i })).toBeVisible()
    const posters = page.getByRole('button', { pressed: false }).filter({ has: page.locator('img') })
    await posters.nth(0).click()
    await posters.nth(1).click()
    await posters.nth(2).click()
    await expect(page.getByText('3 film seçildi')).toBeVisible()
    await page.getByRole('button', { name: 'Devam et' }).click()
    await page.getByRole('button', { name: 'Bitir' }).click()
    await expect(page).toHaveURL('/')
    await expect(page.locator('a[href^="/film/"], a[href^="/dizi/"]').first()).toBeVisible()

    // Sign out from a protected page: straight to /login, nothing carried over.
    await page.goto('/profile')
    await expect(page.getByRole('heading', { name: 'Kayıt Deneme' })).toBeVisible()
    await signOutViaMenu(page)

    await signIn(page, { email, password: PASSWORD })
    await expect(page).toHaveURL('/')
    await expect(page.locator('[aria-haspopup="menu"]')).toContainText('Kayıt Deneme')
  })

  test('guests see what a members-only page is for, sign in with a way back, and a wrong password is refused', async ({ page, request }) => {
    await page.goto('/library/watched')
    // A guest stays in the app: the page explains itself instead of throwing them at a login form.
    await expect(page).toHaveURL('/library/watched')
    const gate = page.getByTestId('member-gate')
    await expect(gate.getByRole('heading', { level: 1 })).toContainText('İzlediklerin ve')
    await gate.getByRole('link', { name: 'Giriş yap' }).click()
    await expect(page).toHaveURL(/\/login\?returnTo=%2Flibrary%2Fwatched/)

    const member = await createMember(request)
    await page.getByLabel('E-posta').fill(member.email)
    await page.getByLabel('Şifre', { exact: true }).fill('Wrong-pass1')
    await page.getByRole('button', { name: 'Giriş yap' }).click()
    await expect(page.getByRole('alert')).toContainText('E-posta veya şifre hatalı')

    await page.getByLabel('Şifre', { exact: true }).fill(member.password)
    await page.getByRole('button', { name: 'Giriş yap' }).click()
    await expect(page).toHaveURL('/library/watched') // back where they were heading
  })

  test('the session survives a reload (httpOnly refresh cookie) and signing out ends it', async ({ page, request }) => {
    const member = await createMember(request)
    await signIn(page, member)
    await expect(page).toHaveURL('/')

    await page.reload()
    await expect(page.locator('[aria-haspopup="menu"]')).toContainText(member.displayName)
    const cookies = await page.context().cookies()
    const refresh = cookies.find((c) => c.name === 'cinematch_rt')
    expect(refresh?.httpOnly).toBe(true)
    expect(refresh?.sameSite).toBe('Strict')
    expect(await page.evaluate(() => document.cookie)).not.toContain('cinematch_rt') // not readable from script

    await signOutViaMenu(page)
    await page.goto('/profile')
    // A later guest visit shows the gate, whose sign-in link still remembers where it was heading.
    await page.getByTestId('member-gate').getByRole('link', { name: 'Giriş yap' }).click()
    await expect(page).toHaveURL(/\/login\?returnTo=%2Fprofile/)
  })
})
