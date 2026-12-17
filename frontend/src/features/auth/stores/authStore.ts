import { defineStore } from 'pinia'
import { http } from '@/shared/api/http'
export type Account = {
  id: string
  userName: string
  displayName?: string | null
  isActive: boolean
  isAdmin: boolean
  mustChangePassword: boolean
}
export const useAuth = defineStore('auth', {
  state: () => ({ user: null as Account | null, ready: false }),
  actions: {
    async refresh() {
      this.user = (await http.get<Account>('auth/me')).data || null
      this.ready = true
    },
    async login(userName: string, password: string) {
      this.user = (await http.post<Account>('auth/login', { userName, password })).data
    },
    async change(oldPassword: string, password: string) {
      await http.post('auth/change-password', { oldPassword, password })
      await this.refresh()
    },
    async rename(displayName: string) {
      this.user = (await http.put<Account>('auth/display-name', { displayName })).data
    },
    async logout() {
      await http.post('auth/logout')
      this.user = null
    },
  },
})
