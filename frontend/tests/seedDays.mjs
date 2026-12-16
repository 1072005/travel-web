import { request } from '@playwright/test'
const url = process.env.TEST_URL || 'https://localhost:5178'
if (!/^https:\/\/localhost:\d+$/.test(url)) throw Error('Local fixtures only')
const client = await request.newContext({ baseURL: url + '/api/v1/', ignoreHTTPSErrors: true })
async function ok(response) {
  if (!response.ok()) throw Error(response.status() + ' ' + response.url())
  return response
}
async function csrf() {
  return { 'X-CSRF': (await (await client.get('auth/csrf')).json()).token }
}
try {
  await ok(
    await client.post('auth/login', {
      data: { userName: 'admin', password: process.env.BootstrapPassword },
      headers: await csrf(),
    }),
  )
  const headers = await csrf()
  const places = await (await ok(await client.get('places?size=100'))).json()
  const names = [
    '飯店附近的咖啡廳',
    '大阪車站',
    '大阪城公園',
    '大阪燒 きじ',
    '心齋橋・道頓堀',
    '燒肉力丸',
    '大阪難波格蘭德酒店',
  ]
  const points = [
    [34.6958, 135.4885],
    [34.70249, 135.49595],
    [34.6873, 135.5262],
    [34.7052, 135.4991],
    [34.6687, 135.5013],
    [34.6665, 135.504],
    [34.6645, 135.5016],
  ]
  const ids = []
  for (const [i, name] of names.entries()) {
    const results = places.filter((p) => p.data.name === name)
    if (results.length !== 1) throw Error('Require one sample place: ' + name)
    const p = results[0]
    ids.push(p.id)
    if (p.data.latitude == null && p.data.longitude == null)
      await ok(
        await client.patch('places/' + p.id, {
          headers: { ...headers, 'If-Match': '"' + p.version + '"' },
          data: { latitude: points[i][0], longitude: points[i][1] },
        }),
      )
  }
  const plans = [
    [
      '抵達大阪，漫步市區',
      [
        [0, '07:00', '08:00'],
        [1, '08:30', '09:30'],
        [2, '11:00', '12:30'],
        [3, '13:00', '14:00'],
        [4, '15:00', '18:00'],
        [5, '19:00', '20:00'],
        [6, '21:00', '22:00'],
      ],
    ],
    [
      '梅田散策與大阪美食',
      [
        [1, '10:00', '11:30'],
        [3, '12:00', '13:00'],
      ],
    ],
    [
      '大阪城賞櫻',
      [
        [0, '08:00', '09:00'],
        [2, '10:00', '13:00'],
      ],
    ],
    [
      '心齋橋購物與道頓堀夜景',
      [
        [4, '14:00', '18:00'],
        [5, '18:30', '20:00'],
      ],
    ],
    [
      '收拾行李，準備返程',
      [
        [6, '08:00', '09:00'],
        [1, '10:00', '11:00'],
      ],
    ],
  ]
  const existing = (await (await ok(await client.get('itinerary'))).json()).days
  for (const [n, [title, rows]] of plans.entries()) {
    const date = '2025-04-' + (10 + n)
    if (existing.some((d) => d.localDate === date)) continue
    await ok(
      await client.put('itinerary/' + date, {
        headers,
        data: {
          title,
          items: rows.map(([i, a, b]) => ({
            placeId: ids[i],
            startTime: a + ':00',
            endTime: b + ':00',
            note: '',
          })),
        },
      }),
    )
  }
} finally {
  await client.dispose()
}
