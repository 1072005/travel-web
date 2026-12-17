// Only for disposable localhost previews with the seven reference places.
import { chromium } from '@playwright/test'
import { readFile } from 'node:fs/promises'
import { randomBytes } from 'node:crypto'
const origin = process.env.TEST_URL
if (!/^https:\/\/localhost:\d+$/.test(origin) || !process.env.DESIGN_FILE)
  throw Error('Requires isolated local test URL and design')
const base = origin + '/api/v1/'
const browser = await chromium.launch({ channel: 'chrome' })
try {
  const page = await browser.newPage({
    ignoreHTTPSErrors: true,
    viewport: { width: 1600, height: 1100 },
  })
  await page.setContent(
    '<style>body{margin:0}</style><img src="data:image/png;base64,' +
      (await readFile(process.env.DESIGN_FILE)).toString('base64') +
      '">',
  )
  await page.evaluate(() => document.images[0].decode())
  const a = page.request
  const check = async (r) => {
    if (!r.ok()) throw Error(r.status() + ' ' + r.url())
    return r
  }
  const csrf = async (api) => ({
    'X-CSRF': (await (await api.get(base + 'auth/csrf')).json()).token,
  })
  const login = async (api, userName, password) =>
    check(
      await api.post(base + 'auth/login', {
        headers: await csrf(api),
        data: { userName, password },
      }),
    )
  await login(a, 'admin', process.env.BootstrapPassword)
  const headers = await csrf(a)
  const accounts = await (await check(await a.get(base + 'admin/users'))).json()
  const existing = accounts.filter((u) => u.isActive && !u.isAdmin)
  if (existing.length || accounts.length !== 1 || !accounts[0].isAdmin)
    throw Error('Only initialize fresh demo')
  const people = [accounts.find((u) => u.isAdmin), ...existing]
  const clients = []
  for (let i = people.length; i < 5; i++) {
    const userName = 'sample-' + i
    const password = 'Aa8!' + randomBytes(32).toString('hex')
    const u = await (
      await check(await a.post(base + 'admin/users', { headers, data: { userName, password } }))
    ).json()
    people.push(u)
    const api = (await browser.newContext({ ignoreHTTPSErrors: true })).request
    await login(api, userName, password)
    await check(
      await api.post(base + 'auth/change-password', {
        headers: await csrf(api),
        data: { oldPassword: password, password: 'Ab9!' + randomBytes(32).toString('hex') },
      }),
    )
    clients.push(api)
  }
  const coords = [
    [855, 247],
    [848, 364],
    [855, 478],
    [855, 587],
    [855, 790],
  ]
  for (const [i, u] of people.entries()) {
    const [x, y] = coords[i]
    const buffer = await page.screenshot({ clip: { x, y, width: 36, height: 36 } })
    await check(
      await a.post(base + 'companions/' + u.id + '/avatar', {
        headers,
        multipart: { file: { name: 'portrait.png', mimeType: 'image/png', buffer } },
      }),
    )
  }
  const first = (await (await a.get(base + 'itinerary')).json()).days[0]
  if (first?.title === '抵達大阪，漫步市區' && first.items.length === 7 && clients.length) {
    const notes = [
      '享用早餐，準備展開大阪之旅',
      '參觀大阪車站周邊，逛街與補給旅途用品',
      '參觀天守閣、散步於廣大的城公園',
      '人氣老店，品嚐正宗的大阪燒',
      '逛街購物、體驗大阪熱鬧氛圍',
      '人氣燒肉店，享用優質和牛與多樣燒肉',
      '返回飯店休息，為明天的行程養精蓄銳',
    ]
    for (const [i, s] of first.items.entries()) {
      const index = [0, 1, 2, 3, 0, 4, 2][i]
      const api = index === 0 ? a : clients[(index - 1) % clients.length]
      await check(
        await api.patch(base + 'places/' + s.place.id, {
          headers: { ...(await csrf(api)), 'If-Match': '"' + s.place.version + '"' },
          data: { description: notes[i] },
        }),
      )
    }
  }
} finally {
  await browser.close()
}
