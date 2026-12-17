import { test, expect } from '@playwright/test'
test('手機修改公開暱稱、重新整理並清除', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/login')
  await page.getByLabel('帳號').fill('admin')
  await page.getByLabel('密碼').fill(process.env.BootstrapPassword!)
  await page.getByRole('button', { name: '登入' }).click()
  await page.waitForURL('**/')
  const menu = page.locator('header summary')
  for (const value of ['大阪旅人', '']) {
    await menu.click()
    await page.locator('header').getByText('修改顯示名稱').click()
    await page.getByLabel('顯示名稱', { exact: true }).fill(value)
    if (value) await expect(page.locator('form .portrait')).toHaveText('大阪')
    await page.getByRole('button', { name: '儲存名稱' }).click()
    await page.waitForURL('**/')
    await page.reload()
    await expect(menu).toHaveText(value || 'admin')
    if (value) await expect(page.locator('.portrait[title="大阪旅人"]').first()).toBeAttached()
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390)
  }
})
