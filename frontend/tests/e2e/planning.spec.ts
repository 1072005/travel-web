import { test, expect } from '@playwright/test'
test('同時段提案、獨立選票、比較、重開及撤回', async ({ page }) => {
  await page.goto('/login')
  await page.getByLabel('帳號').fill('admin')
  await page.getByLabel('密碼').fill(process.env.BootstrapPassword!)
  await page.getByRole('button', { name: '登入' }).click()
  await expect(page.locator('.entry').first()).toBeVisible()
  const api = '/api/v1/',
    req = page.request
  const get = async (url: string) => (await req.get(api + url)).json()
  const headers = async () => ({ 'X-CSRF': (await get('auth/csrf')).token })
  const date = '2033-09-11',
    url = 'itinerary/' + date
  const [a, b] = (await get('itinerary')).days[0].items
  const created = await req.put(api + url, {
    headers: await headers(),
    data: {
      title: '規劃驗收',
      items: [{ placeId: a.place.id, startTime: '11:00:00', endTime: '12:30:00', note: '' }],
    },
  })
  expect(created.ok()).toBeTruthy()
  try {
    await page.goto('/?day=' + date)
    await page.locator('.offer').click()
    await page.getByText('新增提案', { exact: true }).click()
    const dialog = page.locator('dialog[open]')
    await expect(dialog.getByLabel('開始時間')).toHaveValue('11:00')
    await dialog.getByText(b.place.data.name, { exact: true }).first().click()
    await dialog.getByText('送出提案').click()
    const options = page.locator('.option')
    await expect(options).toHaveCount(2)
    await expect(page.locator('footer select')).toHaveValue(
      (await get('planning/' + date)).slots[0].options.find(
        (o: { original: boolean }) => !o.original,
      ).id,
    )
    await options.filter({ hasText: b.place.data.name }).locator('.vote').click()
    await expect(options.first()).toContainText(b.place.data.name)
    await options.last().locator('.vote').click()
    await expect(options.first()).toContainText(a.place.data.name)
    await expect(options.first()).toContainText('已投票')
    await page.reload()
    await expect(options.first()).toContainText('已投票')
    for (const width of [1586, 390, 360]) {
      await page.setViewportSize({ width, height: 800 })
      if (width < 1000) await page.getByRole('button', { name: '地圖', exact: true }).click()
      await page.getByText('比較路線', { exact: true }).click()
      await page.locator('.choices').getByText('我的路線').click()
      await expect(page.locator('.changes')).toContainText('1 處不同')
      await expect(page.locator('.compare-pin')).toHaveCount(1)
      if (width < 1000) {
        const overview = page.getByRole('button', { name: '全覽' })
        await overview.click()
        await expect(page.locator('.pin-card .quick-vote')).toBeVisible()
        const a = await overview.boundingBox(),
          b = await page.locator('.changes').boundingBox()
        expect(a!.x + a!.width).toBeLessThanOrEqual(b!.x)
      }
      await page.locator('.changes summary').click()
      await page.getByText('結束比較').click()
      if (width < 1000) await page.getByText('返回行程').click()
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(width)
    }
    page.on('dialog', (d) => d.accept())
    await options.first().locator('.more').click()
    await page.getByText('定案', { exact: true }).click()
    await expect(page.locator('.vote')).toHaveCount(0)
    await page.getByText('重新開放投票').click()
    await options.first().locator('.vote').click()
    await expect(page.getByText('尚未投票')).toBeVisible()
    await options.filter({ hasText: b.place.data.name }).locator('.more').click()
    await page.getByText('撤回提案').click()
    await expect(page.locator('.entry')).toHaveCount(1)
    await expect(page.locator('.entry')).toContainText(a.place.data.name)
  } finally {
    const data = await get('planning/' + date)
    const cmd = async (action: string, candidateId: string | null, version: string) =>
      req.post(api + 'planning/' + date, {
        headers: await headers(),
        data: { slotId: data.slots[0].id, action, candidateId, version },
      })
    const s = data.slots[0]
    if (s.finalId) await cmd('reopen', null, s.revision)
    if (s.myVote) await cmd('vote', null, s.voteVersion)
    if (s.myChoice) await cmd('choice', null, s.choiceVersion)
    for (const o of s.options) if (!o.original) await cmd('withdraw', o.id, o.version)
    const version = (await get('planning/' + date)).version
    expect(
      (
        await req.delete(api + url, {
          headers: { ...(await headers()), 'If-Match': '"' + version + '"' },
        })
      ).ok(),
    ).toBeTruthy()
  }
})
