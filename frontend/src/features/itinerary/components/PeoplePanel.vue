<script setup lang="ts">
import { ref } from 'vue'
import { useAuth } from '@/features/auth/stores/authStore'
import { attempt, message } from '@/shared/api/http'
import { invite, upload, type Member } from '../api/companions'
import PortraitBadge from './PortraitBadge.vue'
defineProps<{ people: Member[] }>()
const auth = useAuth(),
  name = ref(''),
  link = ref('')
async function copy() {
  try {
    await navigator.clipboard.writeText(link.value)
    message.value = '邀請已複製'
  } catch {
    message.value = '請選取上方連結複製'
  }
}
function send() {
  attempt(async () => {
    link.value = await invite(name.value)
  })
}
function photo(e: Event) {
  const file = (e.target as HTMLInputElement).files?.[0]
  if (file && auth.user)
    attempt(async () => {
      await upload(auth.user!.id, file)
      location.reload()
    })
}
</script>
<template>
  <div class="grid gap-4">
    <div class="flex flex-wrap gap-2 items-center">
      <div v-for="person in people" :key="person.alias" class="flex items-center gap-2 break-all">
        <PortraitBadge :member="person" />{{ person.displayName || '旅伴' }}
      </div>
      {{ people.length }}
      位旅伴
    </div>
    <RouterLink v-if="auth.user" class="btn border" to="/account/profile">修改顯示名稱</RouterLink>
    <label v-if="auth.user"
      >更換我的公開頭像（最多 1 MB）<input
        type="file"
        accept="image/png,image/jpeg,image/webp"
        @change="photo"
    /></label>
    <template v-if="auth.user?.isAdmin">
      <RouterLink class="btn border" to="/admin/users">管理旅伴帳號</RouterLink>
      <form v-if="!link" class="grid gap-3" @submit.prevent="send">
        <label
          >新旅伴帳號<input v-model.trim="name" required maxlength="60" autocomplete="off"
        /></label>
        <button class="primary">產生邀請連結</button>
      </form>
      <template v-else
        ><p>請只把這個一次性連結傳給 {{ name }}，有效期限 24 小時。</p>
        <input
          :value="link"
          readonly
          aria-label="邀請連結"
          @focus="($event.target as HTMLInputElement).select()"
        />
        <button class="primary" @click="copy">複製邀請</button></template
      >
    </template>
    <p v-else>只有管理員能建立邀請。已加入的旅伴可登入共同編輯。</p>
    <RouterLink v-if="!auth.user" class="primary" to="/login">登入</RouterLink>
    <p v-if="message">{{ message }}</p>
  </div>
</template>
