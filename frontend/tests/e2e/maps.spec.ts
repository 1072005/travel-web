import { test, expect } from '@playwright/test'
for (const width of [360, 390, 1586]) {
  test('首日七站均可直接點選 ' + width, async ({ page }) => {
    await page.setViewportSize({ width, height: width === 1586 ? 992 : 800 })
    await page.goto('/')
    await page.locator('.stop-main').nth(2).click()
    const pins = page.locator('.stop-pin')
    await expect(pins).toHaveCount(7)
    for (let index = 0; index < 7; index++) {
      const label = await page.locator('.entry h2').nth(index).innerText()
      await pins.nth(index).click({ timeout: 3000 })
      await expect(page.locator('.pin-card b')).toHaveText(label)
    }
    await page.getByRole('button', { name: '全覽' }).click()
    await page.getByLabel('搜尋地點', { exact: true }).fill('大阪城')
    await page.getByRole('button', { name: '3. 大阪城公園' }).click()
    await expect(page.locator('.pin-card')).toContainText('11:00')
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(width)
  })
}
