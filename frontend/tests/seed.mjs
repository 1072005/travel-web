// Optional local developer fixture. Run against an empty development DB.
import { chromium } from '@playwright/test'
import { readFile } from 'node:fs/promises'
const browser = await chromium.launch({ channel: process.env.CHROME_CHANNEL || 'chrome' })
try {
  const page = await browser.newPage({
    viewport: { width: 1600, height: 1100 },
    ignoreHTTPSErrors: true,
  })
  const url = process.env.TEST_URL || 'https://localhost:5178'
  if (!/^https:\/\/localhost:\d+$/.test(url)) throw Error('Local fixtures only')
  const base = url + '/api/v1/'
  const api = page.request
  const check = async (r) => {
    if (!r.ok()) throw new Error('HTTP ' + r.status())
    return r
  }
  const token = async () => ({ 'X-CSRF': (await (await api.get(base + 'auth/csrf')).json()).token })
  await check(
    await api.post(base + 'auth/login', {
      data: { userName: 'admin', password: process.env.BootstrapPassword },
      headers: await token(),
    }),
  )
  const headers = await token()
  const places = [
    ['飯店附近的咖啡廳', '餐廳', '享用早餐，準備展開大阪之旅。', 224, 60, 900],
    ['大阪車站', '交通', '參觀大阪車站周邊，補給旅途用品。', 337, 60, 0],
    ['大阪城公園', '景點', '參觀天守閣，在公園散步，欣賞護城河畔的櫻花。', 453, 90, 0],
    ['大阪燒 きじ', '餐廳', '人氣老店，品嚐大阪燒。', 565, 60, 1500],
    ['心齋橋・道頓堀', '購物', '逛街購物，體驗大阪熱鬧氛圍。', 665, 180, null],
    ['燒肉力丸', '餐廳', '享用優質和牛與多樣燒肉。', 769, 60, 3500],
    ['大阪難波格蘭德酒店', '住宿', '返回飯店休息，為明天的行程養精蓄銳。', 875, 60, null],
  ]
  if (process.env.DESIGN_FILE) {
    const png = await readFile(process.env.DESIGN_FILE)
    await page.setContent('<img src="data:image/png;base64,' + png.toString('base64') + '">')
    await page.evaluate(() => {
      document.body.style.margin = '0'
      return document.images[0].decode()
    })
  }
  let selected
  for (const [name, category, description, y, durationMinutes, estimatedCost] of places.reverse()) {
    const data = {
      name,
      category,
      description,
      durationMinutes,
      estimatedCost,
      currency: 'JPY',
      status: 'Confirmed',
      address: y === 453 ? '大阪市中央區大阪城 1-1' : '日本・大阪',
    }
    const p = await (await check(await api.post(base + 'places', { headers, data }))).json()
    if (y === 453) selected = p.id
    if (process.env.DESIGN_FILE) {
      const buffer = await page.screenshot({
        clip: {
          x: y === 453 ? 22 : 337,
          y: y === 453 ? 94 : y,
          width: y === 453 ? 217 : 132,
          height: y === 453 ? 139 : 82,
        },
      })
      await check(
        await api.post(base + 'places/' + p.id + '/images', {
          headers: { ...headers, 'If-Match': '"' + p.version + '"' },
          multipart: {
            altText: name,
            file: { buffer, name: 'fixture.png', mimeType: 'image/png' },
          },
        }),
      )
    }
  }
  console.log(url + '/places/' + selected)
} finally {
  await browser.close()
}
