<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { attempt, message } from '@/shared/api/http'
import { join } from '../api/companions'
const params = new URLSearchParams(location.hash.slice(1))
history.replaceState(history.state, '', '/join')
const password = ref(''),
  router = useRouter()
function submit() {
  attempt(async () => {
    await join(params.get('id') || '', params.get('token') || '', password.value)
    await router.replace('/login')
    message.value = '設定完成，請登入'
  })
}
</script>
<template>
  <form class="panel max-w-md" @submit.prevent="submit">
    <h1>加入漫遊</h1>
    <p>旅伴帳號 {{ params.get('userName') }}</p>
    <label
      >設定密碼<input
        v-model="password"
        required
        minlength="10"
        type="password"
        autocomplete="new-password"
    /></label>
    <p>至少 10 碼，包含大小寫、數字與符號。</p>
    <button class="primary">接受邀請</button>
  </form>
</template>
