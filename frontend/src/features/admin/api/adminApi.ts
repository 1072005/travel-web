import { http } from '@/shared/api/http'
import type { Account } from '@/features/auth/stores/authStore'
export type Audit = {
  id: string
  actorId: string
  entityId: string
  entityType: string
  action: string
  source: string
  createdAt: string
  beforeJson: string | null
  afterJson: string
}
const users = 'admin/users'
export const accounts = async () => (await http.get<Account[]>(users)).data
export const history = async (page: number) =>
  (await http.get<Audit[]>('admin/audit-logs', { params: { page } })).data
export const toggle = (a: Account) => http.patch(users + '/' + a.id, { isActive: !a.isActive })
export const create = (userName: string, password: string) =>
  http.post(users, { userName, password })
export const reset = (id: string, password: string) =>
  http.post(users + '/' + id + '/reset-password', { password })
export const restore = (log: Audit) =>
  http.post('admin/places/' + log.entityId + '/restore', null, {
    headers: { 'If-Match': '"' + JSON.parse(log.afterJson).Version + '"' },
  })
