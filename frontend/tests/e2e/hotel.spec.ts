import { test, expect } from '@playwright/test'
test('每日旅館往返、切換日期及移除', async ({ page }) => {
  await page.goto('/login')
  await page.getByLabel('帳號').fill('admin')
  await page.getByLabel('密碼').fill(process.env.BootstrapPassword!)
  await page.getByRole('button', { name: '登入' }).click()
  await expect(page.locator('.entry').first()).toBeVisible()
  const api = '/api/v1/',
    req = page.request
  const get = async (url: string) => (await req.get(api + url)).json()
  const headers = async () => ({ 'X-CSRF': (await get('auth/csrf')).token })
  const [a, b, , , , , hotel] = (await get('itinerary')).days[0].items
  const dates = ['2034-01-11', '2034-01-12'],
    made: string[] = []
  const point = hotel.place.data.latitude + ',' + hotel.place.data.longitude
  const pins = page.locator('.stop-pin')
  const go = async (date: string) => {
    await page.goto('/?day=' + date)
    await expect(page.locator('.chooser')).toBeAttached()
  }
  try {
    for (const date of dates) {
      const res = await req.put(api + 'itinerary/' + date, {
        headers: await headers(),
        data: {
          title: '大阪住宿測試',
          items: [a, b].map((s) => ({
            placeId: s.place.id,
            startTime: s.startTime,
            endTime: s.endTime,
            note: '',
          })),
        },
      })
      expect(res.ok()).toBeTruthy()
      made.push(date)
    }
    await go(dates[0])
    const edit = page.locator('.edit-hotel')
    await edit.click()
    await page.getByLabel('搜尋旅館').fill(hotel.place.data.name)
    await page
      .locator('.hotel-list button')
      .filter({ hasText: hotel.place.data.name })
      .first()
      .click()
    await page.getByText('儲存旅館').click()
    await expect(page.locator('.lodging')).toContainText(hotel.place.data.name)
    await expect(pins).toHaveCount(3)
    await expect(page.locator('.row')).toHaveCount(2)
    await page.reload()
    await expect(page.locator('.hotel-pin')).toHaveCount(1)
    await page.locator('.hotel-pin').click()
    await expect(page.locator('.pin-card')).toContainText(hotel.place.data.name)
    await pins.last().click()
    await expect(page.locator('.pin-card')).toContainText(b.place.data.name)
    const maps = new URL((await page.locator('.map-actions a').getAttribute('href'))!)
    expect(maps.searchParams.get('origin')).toBe(point)
    expect(maps.searchParams.get('destination')).toBe(point)
    expect(maps.searchParams.get('waypoints')?.split('|')).toHaveLength(2)
    await go(dates[1])
    await expect(pins).toHaveCount(2)
    await page.setViewportSize({ width: 360, height: 800 })
    await edit.click()
    await page.getByText('沿用前一天', { exact: false }).click()
    await page.getByText('儲存旅館').click()
    await expect(page.locator('.location')).toBeVisible()
    await page.locator('.location').click()
    await expect(page.locator('.pin-card')).toContainText(hotel.place.data.name)
    await page.getByText('返回行程').click()
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(360)
    await edit.click()
    page.once('dialog', (d) => d.accept())
    await page.getByText('取消設定').click()
    await expect(edit).toContainText('設定旅館')
    await expect(pins).toHaveCount(2)
    await go(dates[0])
    await expect(page.locator('.location')).toContainText(hotel.place.data.name)
  } finally {
    for (const date of made) {
      const version = (await get('planning/' + date)).version
      expect(
        (
          await req.delete(api + 'itinerary/' + date, {
            headers: { ...(await headers()), 'If-Match': '"' + version + '"' },
          })
        ).ok(),
      ).toBeTruthy()
    }
  }
})
