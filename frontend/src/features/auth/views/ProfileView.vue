<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { useAuth } from '../stores/authStore'
import { attempt, message } from '@/shared/api/http'
import PortraitBadge from '@/features/itinerary/components/PortraitBadge.vue'
const auth = useAuth()
const router = useRouter()
const name = ref(auth.user?.displayName || '')
const saving = ref(false)
async function save() {
  if (saving.value) return
  saving.value = true
  try {
    await attempt(async () => {
      await auth.rename(name.value.trim())
      await router.push('/')
      message.value = '顯示名稱已更新'
    })
  } finally {
    saving.value = false
  }
}
</script>
<template>
  <form class="panel max-w-md grid gap-4" @submit.prevent="save">
    <h1>修改顯示名稱</h1>
    <p>登入帳號仍為 {{ auth.user?.userName }}。顯示名稱會公開在旅伴名單與行程中。</p>
    <label
      >顯示名稱<input v-model="name" autocomplete="nickname" maxlength="24" placeholder="輸入暱稱"
    /></label>
    <div class="flex gap-3 items-center">
      <PortraitBadge :member="{ displayName: name.trim(), alias: '', photo: false }" />
      <span class="break-all">{{ name.trim() || '旅伴' }}</span>
    </div>
    <p class="text-slate-600">最多 24 字。留空儲存可移除名稱，沒有照片時會用名稱縮寫當頭像。</p>
    <div class="flex gap-3">
      <button class="primary" :disabled="saving">儲存名稱</button
      ><RouterLink class="btn" to="/">取消</RouterLink>
    </div>
  </form>
</template>
