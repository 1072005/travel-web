<script setup lang="ts">
import { ref, computed } from 'vue'
import { useAuth } from '../stores/authStore'
import { useRouter, useRoute } from 'vue-router'
import { attempt } from '@/shared/api/http'
const auth = useAuth(),
  route = useRoute(),
  router = useRouter()
const change = computed(() => route.path === '/account/password')
const name = ref(''),
  password = ref(''),
  old = ref('')
function submit() {
  attempt(async () => {
    if (change.value) await auth.change(old.value, password.value)
    else await auth.login(name.value, password.value)
    password.value = ''
    old.value = ''
    if (auth.user?.mustChangePassword) {
      await router.push({ path: '/account/password', query: route.query })
      return
    }
    const url = String(route.query.returnTo || '')
    if (url.startsWith('/connect/authorize?')) location.assign(url)
    else
      await router.push({ path: '/', query: { intent: route.query.intent, day: route.query.day } })
  })
}
</script>
<template>
  <form class="panel max-w-md" @submit.prevent="submit">
    <h1>{{ change ? '修改密碼' : '登入漫遊' }}</h1>
    <p v-if="auth.user?.mustChangePassword">首次登入或重設後請先修改密碼。</p>
    <label v-if="!change">帳號<input v-model="name" autocomplete="username" required /></label>
    <label v-else
      >目前密碼<input v-model="old" type="password" autocomplete="current-password" required
    /></label>
    <label
      >{{ change ? '新密碼' : '密碼'
      }}<input
        v-model="password"
        :autocomplete="change ? 'new-password' : 'current-password'"
        type="password"
        required
    /></label>
    <p v-if="change">使用至少 10 碼，包含大小寫、數字與符號。</p>
    <button class="primary">{{ change ? '更新密碼' : '登入' }}</button>
  </form>
</template>
