import { request } from '@playwright/test'
import { createHash, randomBytes } from 'node:crypto'
import { pathToFileURL } from 'node:url'
const issuer = 'https://localhost:8443'
const api = await request.newContext({ baseURL: issuer })
const check = async (r) => {
  if (!r.ok()) throw new Error('HTTP ' + r.status())
  return r
}
const csrf = async () => ({ 'X-CSRF': (await (await api.get('/api/v1/auth/csrf')).json()).token })
await check(
  await api.post('/api/v1/auth/login', {
    headers: await csrf(),
    data: { userName: 'admin', password: process.env.BootstrapPassword },
  }),
)
const verifier = randomBytes(48).toString('base64url')
const fields = {
  client_id: 'travel-client',
  redirect_uri: 'http://localhost:9888/callback',
  response_type: 'code',
  scope: 'places.read places.write itinerary.write',
  resource: issuer + '/mcp',
  code_challenge: createHash('sha256').update(verifier).digest('base64url'),
  code_challenge_method: 'S256',
}
const consent = await check(await api.get('/connect/authorize', { params: fields }))
if (!(await consent.text()).includes('允許')) throw Error('consent missing')
const redirect = await api.post('/connect/authorize', {
  form: { ...fields, decision: 'yes' },
  headers: await csrf(),
  maxRedirects: 0,
})
if (redirect.status() !== 302) throw Error('redirect ' + redirect.status())
const code = new URL(redirect.headers().location).searchParams.get('code')
const token = await check(
  await api.post('/connect/token', {
    form: {
      grant_type: 'authorization_code',
      client_id: fields.client_id,
      redirect_uri: fields.redirect_uri,
      code_verifier: verifier,
      code,
    },
  }),
)
const { access_token } = await token.json()
await api.dispose()
delete process.env.BootstrapPassword
const { runCli } = await import(pathToFileURL(process.env.INSPECTOR_CLI).href)
await runCli([
  'node',
  'inspector-cli',
  issuer + '/mcp',
  '--method',
  ...(process.argv.length > 2 ? process.argv.slice(2) : ['tools/list']),
  '--header',
  'Authorization: Bearer ' + access_token,
])
