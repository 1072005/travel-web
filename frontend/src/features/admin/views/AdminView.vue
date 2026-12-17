<script setup lang="ts">
import { ref, watch, computed } from 'vue'
import { useRoute } from 'vue-router'
import { attempt, message } from '@/shared/api/http'
import type { Account } from '@/features/auth/stores/authStore'
import * as api from '../api/adminApi'
const route = useRoute(),
  logs = ref<api.Audit[]>([]),
  users = ref<Account[]>([])
const page = ref(1),
  history = computed(() => route.path.endsWith('history'))
const name = ref(''),
  password = ref(''),
  target = ref<Account>()
async function load() {
  users.value = await api.accounts()
  if (history.value) logs.value = await api.history(page.value)
}
watch([page, history], () => attempt(load), { immediate: true })
function submit() {
  attempt(async () => {
    if (target.value) await api.reset(target.value.id, password.value)
    else await api.create(name.value, password.value)
    password.value = name.value = ''
    target.value = undefined
    await load()
    message.value = '帳號已更新'
  })
}
function perform(fn: () => Promise<unknown>) {
  if (confirm('確定執行這項操作？'))
    attempt(async () => {
      await fn()
      await load()
      message.value = '操作完成'
    })
}
function selectAccount(a?: Account) {
  target.value = a
  password.value = ''
}
</script>
<template>
  <main class="panel max-w-3xl">
    <nav class="flex gap-4">
      <RouterLink to="/admin/users">帳號管理</RouterLink
      ><RouterLink to="/admin/history">編輯紀錄</RouterLink>
    </nav>
    <template v-if="history"
      ><h1>編輯紀錄</h1>
      <div v-for="l in logs" :key="l.id" class="border-b py-3">
        <p>
          {{ new Date(l.createdAt).toLocaleString() }} · {{ l.source }} ·
          {{
            users.find((a) => a.id === l.actorId)?.displayName ||
            users.find((a) => a.id === l.actorId)?.userName
          }}
        </p>
        <details>
          <summary>
            {{ l.action }} ·
            {{
              l.entityType === 'Place'
                ? JSON.parse(l.afterJson).Data.Name
                : l.entityType === 'Day'
                  ? '每日行程'
                  : '旅程標題'
            }}
          </summary>
          <pre class="whitespace-pre-wrap">{{ l.beforeJson }} → {{ l.afterJson }}</pre>
        </details>
        <button v-if="l.action === 'delete'" @click="perform(() => api.restore(l))">
          還原景點
        </button>
      </div>
      <button v-if="page > 1" @click="page--">上一頁</button
      ><button v-if="logs.length === 20" @click="page++">下一頁</button>
    </template>
    <template v-else
      ><h1>帳號管理</h1>
      <form class="grid gap-3 sm:grid-cols-2" @submit.prevent="submit">
        <label v-if="!target">帳號<input v-model="name" required /></label>
        <p v-else>重設 {{ target.userName }}</p>
        <label
          >臨時密碼<input
            v-model="password"
            type="password"
            autocomplete="new-password"
            minlength="10"
            required
        /></label>
        <button class="primary">{{ target ? '確認重設' : '新增帳號' }}</button><button
          v-if="target"
          type="button"
          @click="selectAccount(undefined)"
        >
          取消
        </button>
      </form>
      <div v-for="a in users" :key="a.id" class="flex flex-wrap gap-2 items-center border-b py-3">
        <b class="grow">{{ a.userName }}</b><template v-if="!a.isAdmin"
          ><button @click="perform(() => api.toggle(a))">{{ a.isActive ? '停用' : '啟用' }}</button
          ><button @click="selectAccount(a)">重設密碼</button></template
        ><span v-else>管理員</span>
      </div></template
    >
  </main>
</template>
