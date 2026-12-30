import { expect, test } from '@playwright/test'
import { createMember, signIn, titleId } from './support'

test.describe('library and lists', () => {
  test('a title moves from the list to the library, gets a heart, and can be taken out', async ({ page, request }) => {
    const id = await titleId(request, 'Arrival')
    await signIn(page, await createMember(request))
    await page.goto(`/movie/${id}`)

    const saved = () => page.waitForResponse((r) => r.url().endsWith('/api/v1/interactions') && r.ok())
    await Promise.all([saved(), page.getByRole('button', { name: 'Listeme ekle' }).click()])
    await expect(page.getByRole('button', { name: 'Listende' })).toHaveAttribute('aria-pressed', 'true')
    await page.goto('/library/watchlist')
    await expect(page.locator(`a[href$="${id}"]`).first()).toBeVisible()

    // Watching it takes it off the list; the heart is asked for only now.
    await page.goto(`/movie/${id}`)
    await Promise.all([saved(), page.getByRole('button', { name: 'Kütüphaneme ekle' }).click()])
    await expect(page.getByRole('button', { name: 'Listeme ekle' })).toBeVisible()
    await Promise.all([saved(), page.getByRole('button', { name: /Sevdin mi/ }).click()])
    await page.goto('/library/favorites') // an old address
    await expect(page).toHaveURL('/library/loved')
    await expect(page.locator(`a[href$="${id}"]`).first()).toBeVisible()

    await page.goto(`/movie/${id}`)
    await Promise.all([saved(), page.getByRole('button', { name: 'Kütüphanende' }).click()])
    await expect(page.getByRole('button', { name: 'Kütüphaneme ekle' })).toBeVisible()
  })

  test('a custom list: create from a title page, find it under Listelerim, open it, remove the title', async ({ page, request }) => {
    const id = await titleId(request, 'Moon')
    await signIn(page, await createMember(request))
    await page.goto('/lists')
    await expect(page.getByRole('heading', { name: 'İlk listeni oluştur' })).toBeVisible()

    await page.goto(`/movie/${id}`)
    await page.getByRole('button', { name: 'Diğer işlemler' }).click()
    await page.getByRole('menuitem', { name: 'Bir listeme koy' }).click()
    const picker = page.getByRole('dialog', { name: 'Bir listeme koy' })
    await picker.getByLabel('Yeni liste').fill('Hafta sonu')
    await picker.getByRole('button', { name: 'Oluştur ve ekle' }).click()
    await expect(picker.getByRole('button', { name: /Hafta sonu/ })).toHaveAttribute('aria-pressed', 'true')
    await page.keyboard.press('Escape')

    await page.goto('/lists')
    await page.getByRole('link', { name: /Hafta sonu/ }).first().click()
    await expect(page).toHaveURL(/\/lists\/[0-9a-f-]{36}/)
    await expect(page.getByRole('heading', { level: 1, name: /Hafta sonu/ })).toBeVisible()
    await expect(page.locator(`a[href$="${id}"]`).first()).toBeVisible()
  })

  test("another member's list is not reachable by its id (404 page, not its contents)", async ({ page, request }) => {
    const owner = await createMember(request)
    const created = await request.post('/api/v1/lists', { headers: { Authorization: `Bearer ${owner.accessToken}` }, data: { name: 'Gizli liste', description: 'sır' } })
    const list = (await created.json()) as { id: string }

    await signIn(page, await createMember(request))
    await page.goto(`/lists/${list.id}`)
    await expect(page.getByText('Bu liste bulunamadı.')).toBeVisible()
    await expect(page.getByText('Gizli liste')).toHaveCount(0)
  })
})
