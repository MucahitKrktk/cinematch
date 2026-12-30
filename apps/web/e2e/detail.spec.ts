import { expect, test } from '@playwright/test'
import { api, createMember, signIn, titleId } from './support'

const run = Date.now().toString(36) // review texts are unique per run: the stack (and its titles) are shared with earlier runs

test.describe('title page: rating, reviews, where to watch', () => {
  test('rate, write, edit and delete a review; spoilers from others are hidden; reporting works', async ({ page, request }) => {
    const id = await titleId(request, 'Dune')
    const other = await createMember(request, { displayName: `Başka ${run}` })
    const spoiler = await request.put(`/api/v1/media/${id}/review`, { ...api(other), data: { body: `Sonunda herkes ölüyor! ${run}`, containsSpoilers: true } })
    expect(spoiler.status()).toBe(200)

    const me = await createMember(request, { displayName: 'Yorumcu Üye' })
    await signIn(page, me)
    await page.goto(`/movie/${id}`)
    await expect(page.getByRole('heading', { level: 1, name: /Dune/ })).toBeVisible()

    // Other members' spoiler reviews stay hidden until asked.
    const audience = page.locator('#detail-audience').locator('xpath=ancestor::section[1]')
    const spoilerReview = audience.getByTestId('review-item').filter({ hasText: `Başka ${run}` })
    await expect(spoilerReview.getByText('Spoiler içeriyor — göstermek için dokun')).toBeVisible()
    await expect(audience.getByText(`Sonunda herkes ölüyor! ${run}`)).toHaveCount(0)
    await spoilerReview.getByRole('button', { name: /göstermek için dokun/ }).click()
    await expect(audience.getByText(`Sonunda herkes ölüyor! ${run}`)).toBeVisible()

    // Rating: 8 stars, persists across a reload, implies "watched", and can be removed.
    await audience.getByRole('button', { name: '8 puan ver' }).click()
    await expect(audience.getByText('8/10', { exact: true })).toBeVisible()
    await expect(page.getByRole('button', { name: 'Kütüphanende' })).toHaveAttribute('aria-pressed', 'true')
    await page.reload()
    await expect(audience.getByText('8/10', { exact: true })).toBeVisible()

    // Review: write → shown as mine → edit → delete.
    await audience.getByRole('button', { name: 'Yorum yaz' }).first().click()
    const dialog = page.getByRole('dialog', { name: 'Yorum yaz' })
    await dialog.getByRole('button', { name: 'Yorumu gönder' }).click()
    await expect(dialog.getByText('Yorumunu yaz.')).toBeVisible() // empty is refused
    await dialog.getByLabel('Yorumun').fill(`Görsel olarak muazzam. ${run}`)
    await dialog.getByRole('button', { name: 'Yorumu gönder' }).click()
    await expect(dialog).toBeHidden()
    await expect(audience.getByText(`Görsel olarak muazzam. ${run}`)).toBeVisible()
    await expect(audience.getByText('Senin yorumun')).toBeVisible()

    await audience.getByRole('button', { name: 'Yorumunu düzenle' }).click()
    const edit = page.getByRole('dialog', { name: 'Yorumunu düzenle' })
    await expect(edit.getByLabel('Yorumun')).toHaveValue(`Görsel olarak muazzam. ${run}`)
    await edit.getByLabel('Yorumun').fill(`Görsel olarak muazzam, müzik de öyle. ${run}`)
    await edit.getByRole('button', { name: 'Güncelle' }).click()
    await expect(audience.getByText(`Görsel olarak muazzam, müzik de öyle. ${run}`)).toBeVisible()

    // Report the other member's review.
    await spoilerReview.getByRole('button', { name: 'Bildir' }).click()
    const report = page.getByRole('dialog', { name: 'Yorumu bildir' })
    await report.getByRole('button', { name: 'Bildir' }).click()
    await expect(report.getByText('Bir neden seç.')).toBeVisible()
    await report.getByLabel('Spam veya reklam').check()
    await report.getByRole('button', { name: 'Bildir' }).click()
    await expect(spoilerReview.getByText('Bildirdin')).toBeVisible()

    await audience.getByRole('button', { name: 'Yorumunu düzenle' }).click()
    await page.getByRole('button', { name: 'Yorumu sil' }).click()
    await page.getByRole('button', { name: 'Evet, sil' }).click()
    await expect(audience.getByText(`Görsel olarak muazzam, müzik de öyle. ${run}`)).toHaveCount(0)

    await audience.getByRole('button', { name: '8 puanını kaldır' }).click()
    await expect(audience.getByText('Henüz puanlamadın')).toBeVisible()
    await expect(page.getByRole('button', { name: 'Kütüphanende' })).toHaveAttribute('aria-pressed', 'true') // removing keeps it watched
  })

  test('guests see reviews and the community rating, and are asked to sign in to act', async ({ page, request }) => {
    const id = await titleId(request, 'Whiplash')
    const member = await createMember(request, { displayName: `Veren ${run}` })
    await request.put(`/api/v1/media/${id}/rating`, { ...api(member), data: { rating: 9 } })
    await request.put(`/api/v1/media/${id}/review`, { ...api(member), data: { body: `Tempo harika. ${run}`, containsSpoilers: false } })

    await page.goto(`/movie/${id}`)
    const audience = page.locator('#detail-audience').locator('xpath=ancestor::section[1]')
    await expect(audience.getByText(`Tempo harika. ${run}`)).toBeVisible()
    await expect(audience.getByText('Topluluk puanı', { exact: false })).toBeVisible()
    await expect(audience.getByRole('link', { name: 'Yorum yazmak için giriş yap' })).toBeVisible()
    await expect(audience.getByRole('button', { name: /puan ver/ })).toHaveCount(0)
    await audience.getByTestId('review-item').filter({ hasText: `Veren ${run}` }).first().getByRole('button', { name: 'Bildir' }).click()
    // A guest is asked to sign in on the page (no sudden redirect); the prompt's link carries the way back.
    const prompt = page.getByRole('dialog')
    await expect(prompt).toContainText('Sen ne düşünüyorsun?')
    await prompt.getByRole('link', { name: 'Giriş yap' }).click()
    await expect(page).toHaveURL(/\/login\?returnTo=%2F(film|dizi)%2F/)
  })

  test('"Nerede izlenir?" answers honestly, and cast cards open Discover for that person', async ({ page, request }) => {
    const id = await titleId(request, 'Interstellar')
    await page.goto(`/movie/${id}`)

    const where = page.locator('#detail-availability').locator('xpath=ancestor::section[1]')
    await where.scrollIntoViewIfNeeded()
    // The stack has no TMDB credentials: the section must say so, not invent services.
    await expect(where.getByText(/şu an sunulmuyor|bulunamadı|alınamadı/)).toBeVisible()
    await expect(where.locator('img')).toHaveCount(0)

    const castLink = page.locator('#detail-cast').locator('xpath=ancestor::section[1]').locator('a[href^="/kisi/"]').first()
    await expect(castLink).toBeVisible()
    await castLink.click()
    await expect(page).toHaveURL(/\/kisi\/[0-9a-f-]{36}/) // the person page lists their titles
    await expect(page.locator('a[href^="/film/"], a[href^="/dizi/"]').first()).toBeVisible()
  })
})
