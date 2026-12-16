import axios from 'axios'
import { ref } from 'vue'
export const http = axios.create({ baseURL: '/api/v1', timeout: 30000 })
export const message = ref('')
export const code = ref(0)
http.interceptors.request.use(async (config) => {
  if (config.method !== 'get') {
    const { data } = await http.get('auth/csrf')
    config.headers.set('X-CSRF', data.token)
  }
  return config
})
http.interceptors.response.use(
  (r) => r,
  (error) => {
    code.value = error.response?.status || 0
    message.value =
      error.response?.data?.detail ||
      (
        {
          401: '請登入後再操作',
          403: '沒有權限',
          404: '找不到資料',
          413: '圖片過大',
          429: '操作頻繁，請稍後再試',
        } as Record<number, string>
      )[code.value] ||
      '無法完成操作，請檢查網路或輸入內容'
    return Promise.reject(error)
  },
)
export async function attempt(fn: () => Promise<void>) {
  message.value = ''
  code.value = 0
  try {
    await fn()
  } catch (e) {
    if (!axios.isAxiosError(e)) throw e
  }
}
