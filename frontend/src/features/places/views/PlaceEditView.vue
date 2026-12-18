<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { attempt, message, code } from '@/shared/api/http'
import { get, save } from '../api/placeApi'
import { blank, schema, categories, statuses, type Place, type Data } from '../schemas/placeSchema'
import PlaceGallery from '../components/PlaceGallery.vue'
const router = useRouter(),
  route = useRoute()
const id = String(route.params.id || '')
const base = ref<Place>(),
  draft = ref(blank()),
  latest = ref<Place>(),
  busy = ref(false)
if (!id && route.query.hotel) draft.value.category = '住宿'
const fields = {
  address: '地址',
  mapUrl: '地圖網址',
  websiteUrl: '官方網站',
  latitude: '緯度',
  longitude: '經度',
  durationMinutes: '停留分鐘',
  estimatedCost: '預估費用',
  currency: '幣別（如 JPY）',
  openingHoursNote: '營業資訊',
}
const numeric = ['latitude', 'longitude', 'durationMinutes', 'estimatedCost']
onMounted(() =>
  attempt(async () => {
    if (id) {
      base.value = await get(id)
      draft.value = { ...base.value.data }
    }
  }),
)
async function submit() {
  const result = schema.safeParse(
    Object.fromEntries(Object.entries(draft.value).map(([k, v]) => [k, v === '' ? null : v])),
  )
  if (!result.success) {
    message.value =
      '請確認欄位格式與範圍：' +
      ({ ...fields, name: '景點名稱', description: '說明' } as Record<string, string>)[
        String(result.error.issues[0].path[0])
      ]
    return
  }
  if (route.query.hotel && (result.data.latitude == null || result.data.longitude == null)) {
    message.value = '請填寫旅館緯度與經度，才能顯示在地圖上'
    return
  }
  busy.value = true
  try {
    await attempt(async () => {
      const saved = await save(result.data, base.value)
      if (route.query.hotel && route.query.day)
        await router.push({ path: '/', query: { day: route.query.day, hotel: saved.id } })
      else if (!id && route.query.day)
        await router.push({
          path: '/',
          query: { day: route.query.day, add: saved.id, proposal: route.query.proposal },
        })
      else await router.push('/places/' + saved.id)
      message.value = '景點已儲存'
    })
  } finally {
    busy.value = false
  }
}
function compare() {
  attempt(async () => {
    latest.value = await get(id)
  })
}
function reconcile() {
  if (!latest.value || !base.value) return
  const merged = { ...latest.value.data }
  for (const k of Object.keys(merged) as (keyof Data)[])
    if (draft.value[k] !== base.value.data[k]) Object.assign(merged, { [k]: draft.value[k] })
  draft.value = merged
  base.value = latest.value
  latest.value = undefined
}
</script>
<template>
  <main class="panel max-w-3xl">
    <h1>{{ id ? '編輯景點' : '新增地點' }}</h1>
    <p>景點及圖片可能公開，請勿上傳私人資料。{{ id ? '' : '儲存後可在編輯頁面加入相片。' }}</p>
    <div v-if="code === 412 || latest" class="bg-amber-50 p-4">
      <button @click="compare">載入最新資料比對</button>
      <template v-if="latest"
        ><p>上方為目前版本，下方表單保留你的草稿。</p>
        <pre class="whitespace-pre-wrap">{{ latest.data }}</pre>
        <button @click="reconcile">保留我修改的欄位，套用其他更新</button></template
      >
    </div>
    <form v-if="!id || base" class="grid gap-4 sm:grid-cols-2" @submit.prevent="submit">
      <label class="col-span-full"
        >景點名稱<input v-model="draft.name" required maxlength="200"
      /></label>
      <label
        >分類<select v-model="draft.category">
          <option v-for="k in categories" :key="k">{{ k }}</option>
        </select></label
      >
      <label
        >狀態<select v-model="draft.status">
          <option v-for="(label, k) in statuses" :key="k" :value="k">{{ label }}</option>
        </select></label
      >
      <label class="col-span-full"
        >說明<textarea v-model="draft.description" maxlength="4000" />
      </label>
      <label v-for="(label, k) in fields" :key="k"
        >{{ label
        }}<input
          v-model="draft[k]"
          :type="numeric.includes(k) ? 'number' : k.endsWith('Url') ? 'url' : 'text'"
          :step="k === 'estimatedCost' ? 0.01 : k === 'durationMinutes' ? 1 : 'any'"
      /></label>
      <div class="flex gap-3 col-span-full">
        <button class="primary" :disabled="busy">儲存景點</button
        ><RouterLink class="btn" :to="id ? '/places/' + id : '/'">取消</RouterLink>
      </div>
    </form>
    <PlaceGallery v-if="base" v-model="base" />
  </main>
</template>
