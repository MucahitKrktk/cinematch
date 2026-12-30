import { expect, test } from '@playwright/test'
import { createMember, signIn, titleId } from './support'

test.describe('home, discover and search', () => {
  test('home shows recommendation rows with real titles for a signed-in member', async ({ page, request }) => {
    await signIn(page, await createMember(request))
    await expect(page).toHaveURL('/')
    await expect(page.locator('a[href^="/film/"], a[href^="/dizi/"]').first()).toBeVisible()
    expect(await page.locator('a[href^="/film/"], a[href^="/dizi/"]').count()).toBeGreaterThan(5)
  })

  test('discover filters results through the URL', async ({ page }) => {
    await page.goto('/discover')
    await page.getByRole('link', { name: 'Tüm katalog' }).click() // the first page only asks "Canın ne çekiyor?"
    await expect(page).toHaveURL(/browse=all/)
    await expect(page.locator('a[href^="/film/"], a[href^="/dizi/"]').first()).toBeVisible()
    const all = await page.locator('a[href^="/film/"], a[href^="/dizi/"]').count()

    await page.goto('/discover?type=tv')
    await expect(page).toHaveURL(/type=tv/)
    await expect(page.locator('a[href^="/film/"], a[href^="/dizi/"]').first()).toBeVisible()
    const series = await page.locator('a[href^="/film/"], a[href^="/dizi/"]').count()
    expect(series).toBeGreaterThan(0)
    expect(series).toBeLessThan(all) // the catalog has far more films than series

    await page.goto('/discover?type=movie&genre=science-fiction')
    await expect(page.locator('a[href^="/film/"], a[href^="/dizi/"]').first()).toBeVisible()
  })

  test('the search palette (Ctrl+K) finds a title and opens its page', async ({ page, request }) => {
    await page.goto('/')
    await expect(page.locator('a[href^="/film/"], a[href^="/dizi/"]').first()).toBeVisible() // the app is up and listening for the shortcut
    await page.keyboard.press('Control+k')
    const palette = page.getByRole('dialog', { name: 'Ara' })
    await expect(palette).toBeVisible()
    await palette.getByRole('combobox').fill('Parasite')
    const result = palette.getByRole('option', { name: /Parasite/ }).filter({ hasNotText: 'sonuç' }).first() // not the "all results" row
    await expect(result).toBeVisible()
    await result.click()
    await expect(page).toHaveURL(new RegExp(`/(film|dizi)/[a-z0-9-]*${await titleId(request, 'Parasite')}`))
    await expect(page.getByRole('heading', { level: 1, name: /Parasite/ })).toBeVisible()
  })

  test('the search page lists results and an unknown query says so', async ({ page }) => {
    await page.goto('/search?q=Dune')
    await expect(page.locator('a[href^="/film/"], a[href^="/dizi/"]').first()).toBeVisible()
    await page.goto('/search?q=zzzzqqqq-yok')
    await expect(page.locator('a[href^="/film/"], a[href^="/dizi/"]')).toHaveCount(0)
  })
})
