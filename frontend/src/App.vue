<script setup lang="ts">
import { Map, Menu, Share2, LogIn } from '@lucide/vue'
import { ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { message, code, attempt } from '@/shared/api/http'
import { useAuth } from '@/features/auth/stores/authStore'
const auth = useAuth(),
  route = useRoute()
const drawer = ref(false)
const accountMenu = ref<HTMLDetailsElement>()
watch(
  () => route.fullPath,
  () => {
    if (accountMenu.value) accountMenu.value.open = false
  },
)
watch(
  () => route.fullPath,
  () => (drawer.value = false),
)
function logout() {
  attempt(async () => {
    await auth.logout()
    location.assign('/')
  })
}
async function share() {
  try {
    await navigator.clipboard.writeText(location.href)
    message.value = '已複製連結'
  } catch {
    window.prompt('複製連結', location.href)
  }
}
</script>
<template>
  <header class="flex items-center gap-4 border-b px-6">
    <button
      v-if="
        ['/', '/places', '/itinerary'].includes(route.path) ||
        route.path === '/places/' + route.params.id
      "
      class="mobile"
      aria-label="景點導覽"
      @click="drawer = !drawer"
    >
      <Menu />
    </button>
    <RouterLink to="/" class="brand flex items-center gap-2"><Map :size="34" />漫遊</RouterLink>
    <div
      id="context"
      class="desktop flex items-center gap-3 border-l pl-5 font-semibold text-lg min-w-0"
    ></div>
    <div class="grow"></div>
    <div id="companions" class="desktop flex items-center gap-3"></div>
    <button v-if="route.path !== '/join'" class="dark" @click="share"><Share2 />分享</button>
    <RouterLink v-if="!auth.user" to="/login" class="btn"><LogIn />登入</RouterLink>
    <details ref="accountMenu" v-else class="relative">
      <summary class="max-w-40 truncate" :title="auth.user.displayName || auth.user.userName">
        {{ auth.user.displayName || auth.user.userName }}
      </summary>
      <nav class="popover">
        <RouterLink v-if="!auth.user.mustChangePassword" to="/account/profile"
          >修改顯示名稱</RouterLink
        >
        <RouterLink to="/account/password">修改密碼</RouterLink
        ><RouterLink v-if="auth.user.isAdmin" to="/admin/users">帳號管理</RouterLink
        ><RouterLink v-if="auth.user.isAdmin" to="/admin/history">編輯紀錄</RouterLink
        ><button @click="logout">登出</button>
      </nav>
    </details>
  </header>
  <div v-if="message" class="toast" role="alert">
    {{ message }} <a v-if="code === 401" href="/login" target="_blank">另開登入</a>
    <button aria-label="關閉" @click="message = ''">×</button>
  </div>
  <RouterView v-slot="{ Component }"
    ><component :is="Component" v-model:drawer="drawer"
  /></RouterView>
</template>
