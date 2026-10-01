import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { createMember, PASSWORD, signIn } from './support'

test.describe('account settings', () => {
  test('change name, change password (then use the new one), export data, delete the account', async ({ page, request }) => {
    const member = await createMember(request, { displayName: 'Eski Ad' })
    await signIn(page, member)
    await page.goto('/settings')
    await expect(page.getByRole('heading', { level: 1, name: /Hesabın/ })).toBeVisible()

    // display name
    await page.getByLabel('Görünen ad').fill('Yeni Ad')
    await page.getByRole('button', { name: 'Kaydet' }).click()
    await expect(page.getByText('Adın güncellendi.')).toBeVisible()
    await expect(page.locator('[aria-haspopup="menu"]')).toContainText('Yeni Ad')

    // password: wrong current is a field error, the right one works and keeps this session
    const newPassword = 'N3wPassword!y'
    await page.getByLabel('Mevcut şifre').fill('Wrong-pass1')
    await page.getByLabel('Yeni şifre', { exact: true }).fill(newPassword)
    await page.getByLabel('Yeni şifre (tekrar)').fill(newPassword)
    await page.getByRole('button', { name: 'Şifreyi değiştir' }).click()
    await expect(page.getByText('Mevcut şifren hatalı.')).toBeVisible()
    await expect(page).toHaveURL('/settings')
    await page.getByLabel('Mevcut şifre').fill(PASSWORD)
    await page.getByRole('button', { name: 'Şifreyi değiştir' }).click()
    await expect(page.getByText(/Şifren değiştirildi/)).toBeVisible()
    await page.reload()
    await expect(page.locator('[aria-haspopup="menu"]')).toContainText('Yeni Ad') // still signed in

    // export: the member's own data as a JSON download
    const download = page.waitForEvent('download')
    await page.getByRole('button', { name: 'Verilerimi indir' }).click()
    const file = await download
    expect(file.suggestedFilename()).toMatch(/^cinematch-verilerim-\d{8}\.json$/)
    const saved = await file.path()
    const exported = JSON.parse(await readFile(saved, 'utf8')) as { account: { email: string; displayName: string } }
    expect(exported.account).toMatchObject({ email: member.email, displayName: 'Yeni Ad' })

    // delete: needs the password, then the member is gone
    await page.getByRole('button', { name: 'Hesabımı sil' }).click()
    const dialog = page.getByRole('dialog', { name: /Hesabını silmek/ })
    await dialog.getByLabel('Onaylamak için şifreni gir').fill('Wrong-pass1')
    await dialog.getByRole('button', { name: 'Hesabımı kalıcı olarak sil' }).click()
    await expect(dialog.getByText('Şifren hatalı.')).toBeVisible()
    await dialog.getByLabel('Onaylamak için şifreni gir').fill(newPassword)
    await dialog.getByRole('button', { name: 'Hesabımı kalıcı olarak sil' }).click()
    await expect(page).toHaveURL(/\/login$/)

    const again = await request.post('/api/v1/auth/login', { data: { email: member.email, password: newPassword } })
    expect(again.status()).toBe(401)
  })

  test('the legal pages and the forgot-password screen are public', async ({ page }) => {
    await page.goto('/privacy')
    await expect(page.getByRole('heading', { level: 1, name: 'Gizlilik Politikası' })).toBeVisible()
    await page.goto('/terms')
    await expect(page.getByRole('heading', { level: 1, name: 'Kullanım Koşulları' })).toBeVisible()
    await expect(page.locator('footer a[href="/privacy"]')).toBeVisible()

    await page.goto('/forgot-password')
    await page.getByLabel('E-posta').fill('nobody-here@example.com')
    await page.getByRole('button', { name: 'Bağlantı gönder' }).click()
    await expect(page.getByText(/kayıtlı bir hesap varsa/)).toBeVisible() // the same answer whether or not the address exists
  })
})
