import { request } from '@playwright/test'
const baseURL = process.env.TEST_URL || 'https://localhost:8443'
const contexts = await Promise.all(
  Array.from({ length: 30 }, () => request.newContext({ baseURL, ignoreHTTPSErrors: true })),
)
try {
  const times = []
  await Promise.all(
    contexts.map(async (client) => {
      for (let i = 0; i < 11; i++) {
        const start = performance.now()
        const r = await client.get('/api/v1/places')
        if (!r.ok()) throw new Error(String(r.status()))
        await r.json()
        if (i > 0) times.push(performance.now() - start)
      }
    }),
  )
  times.sort((a, b) => a - b)
  console.log({ requests: times.length, p95: times[Math.ceil(times.length * 0.95) - 1] })
} finally {
  await Promise.all(contexts.map((c) => c.dispose()))
}
