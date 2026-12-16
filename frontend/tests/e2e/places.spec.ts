import { test, expect } from '@playwright/test'
for (const width of [360, 390, 1586]) {
  test('景點協作 ' + width, async ({ page }) => {
    await page.setViewportSize({ width, height: width === 1586 ? 992 : 844 })
    const check = async () =>
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
        width,
      )
    await page.goto('/')
    await expect(page.getByRole('button', { name: '新增地點' })).toHaveCount(0)
    await page.getByRole('link', { name: '登入' }).click()
    await page.getByLabel('帳號').fill('admin')
    await page.getByLabel('密碼').fill(process.env.BootstrapPassword!)
    await page.getByRole('button', { name: '登入' }).click()
    await page.waitForURL('**/')
    await page.goto('/places')
    await page.getByText('新增地點').click()
    await check()
    const name = '大阪城公園 ' + Date.now()
    await page.getByLabel('景點名稱').fill(name)
    await page.getByLabel('地址').fill('大阪市中央區大阪城 1-1')
    await page.getByLabel('說明').fill('參觀天守閣，在公園散步。')
    await page.getByText('儲存景點').click()
    await expect(page.locator('.detail h1')).toHaveText(name)
    await check()
    await page.getByRole('link', { name: '編輯', exact: true }).click()
    const buffer = Buffer.from(
      'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=',
      'base64',
    )
    await page
      .locator('input[type=file]')
      .setInputFiles({ name: 'test.png', mimeType: 'image/png', buffer })
    await expect(page.getByText('相簿已更新')).toBeVisible()
    await check()
    await page.getByLabel('說明').fill('更新完成')
    await page.getByText('儲存景點').click()
    await expect(page.locator('.detail')).toContainText('更新完成')
    await expect(page.locator('.hero')).toBeVisible()
    if (width < 1000) await page.getByText('返回清單').click()
    await page.getByLabel('搜尋景點').fill(name)
    await page.getByRole('button', { name: '搜尋', exact: true }).click()
    await expect(page.locator('.entry')).toHaveCount(1)
    await check()
  })
}
