<script setup lang="ts">
import { ref, computed, onMounted, onBeforeUnmount, watch } from 'vue'
import { BedDouble, ArrowRightLeft, X, Search, Plus, Check, ChevronRight } from '@lucide/vue'
import { useAuth } from '@/features/auth/stores/authStore'
import { useRoute, useRouter } from 'vue-router'
import { http, attempt, code, message } from '@/shared/api/http'
import { list, get } from '@/features/places/api/placeApi'
import type { Place } from '@/features/places/schemas/placeSchema'
import type { Day } from '../api/days'
const props = defineProps<{ day: Day; previous?: Place | null }>()
const emit = defineEmits<{ saved: []; locate: [] }>()
const auth = useAuth(),
  route = useRoute(),
  router = useRouter()
const dialog = ref<HTMLDialogElement>(),
  query = ref(''),
  selected = ref<Place>(),
  results = ref<Place[]>([])
const busy = ref(false),
  loading = ref(false),
  version = ref('')
const ready = (p: Place) => p.data.latitude != null && p.data.longitude != null
const choices = computed(() => {
  const entries = [...(query.value ? [] : [props.previous, props.day.hotel]), ...results.value]
  return [...new Map(entries.flatMap((p) => (p ? [[p.id, p] as const] : []))).values()]
})
let generation = 0,
  timer: number
async function search() {
  const n = ++generation
  loading.value = true
  await attempt(async () => {
    const keyword = query.value.trim()
    const found = await list({ keyword, size: 100 })
    if (!keyword && found.length === 100) {
      const hotels = await list({ category: '住宿', size: 100 })
      found.unshift(...hotels)
    }
    if (n === generation)
      results.value = found.sort(
        (a, b) => Number(b.data.category === '住宿') - Number(a.data.category === '住宿'),
      )
  })
  if (n === generation) loading.value = false
}
watch(query, () => {
  generation++
  clearTimeout(timer)
  timer = window.setTimeout(search, 250)
})
onBeforeUnmount(() => {
  generation++
  clearTimeout(timer)
})
function show() {
  version.value = props.day.version
  selected.value = props.day.hotel || undefined
  query.value = ''
  dialog.value?.showModal()
  void search()
}
onMounted(async () => {
  if (auth.user && route.query.hotel && route.query.day === props.day.localDate) {
    const value = String(route.query.hotel)
    show()
    await attempt(async () => {
      selected.value = await get(value)
    })
    await router.replace({ path: '/', query: { day: props.day.localDate } })
  }
})
async function save(clear = false) {
  if (busy.value || (!clear && (!selected.value || !ready(selected.value)))) return
  if (clear && !confirm('取消這天的旅館起終點？原行程和住宿資料會保留。')) return
  busy.value = true
  const url = 'itinerary/' + props.day.localDate + '/hotel',
    config = { headers: { 'If-Match': '"' + version.value + '"' } }
  try {
    await attempt(async () => {
      if (clear) await http.delete(url, config)
      else await http.put(url + '/' + selected.value!.id, null, config)
      dialog.value?.close()
      emit('saved')
    })
  } finally {
    busy.value = false
  }
}
</script>
<template>
  <div v-if="day.hotel || auth.user" class="lodging" :class="{ empty: !day.hotel }">
    <button v-if="day.hotel" class="location" @click="emit('locate')">
      <BedDouble />
      <div class="min-w-0">
        <strong class="block truncate">{{ day.hotel.data.name }}</strong><span
          ><ArrowRightLeft />旅館出發 · 當日返回</span
        >
      </div>
      <ChevronRight />
    </button>
    <button v-if="auth.user" class="edit-hotel" @click="show">
      <BedDouble v-if="!day.hotel" />{{ day.hotel ? '更換旅館' : '設定旅館' }}
    </button>
    <span v-if="!day.hotel" class="hint">設為當天起點與終點</span>
  </div>
  <dialog
    ref="dialog"
    class="day-editor hotel-dialog"
    aria-labelledby="hotel-title"
    @cancel="busy && $event.preventDefault()"
  >
    <div class="flex items-center justify-between">
      <h2 id="hotel-title">設定旅館</h2>
      <button aria-label="關閉旅館設定" :disabled="busy" @click="dialog?.close()"><X /></button>
    </div>
    <p class="text-sm text-slate-600">
      {{ day.localDate }} · 所有路線都會從這裡出發，最後回到旅館。有行程連結的人也能看到旅館位置。
    </p>
    <label class="search-hotel"
      ><Search /><input
        v-model="query"
        autofocus
        type="search"
        aria-label="搜尋旅館"
        placeholder="搜尋旅館名稱或地址"
    /></label>
    <div class="hotel-list">
      <p v-if="loading">搜尋中…</p>
      <p v-else-if="!choices.length">找不到符合的地點，請換個關鍵字或新增旅館。</p>
      <button
        v-for="p in choices"
        :key="p.id"
        :aria-pressed="selected?.id === p.id"
        @click="selected = p"
      >
        <div class="min-w-0">
          <b class="block truncate">{{ p.data.name }}</b><span
            >{{ p.id === previous?.id ? '沿用前一天 · ' : ''
            }}{{ ready(p) ? p.data.address || p.data.category : '需要補上座標' }}</span
          >
        </div>
        <Check v-if="selected?.id === p.id" />
      </button>
    </div>
    <RouterLink
      class="btn text-blue-700"
      :to="{ path: '/places/new', query: { day: day.localDate, hotel: 'new' } }"
      ><Plus />新增旅館</RouterLink
    >
    <div v-if="selected" class="selection">
      已選擇 {{ selected.data.name }}
      <RouterLink
        v-if="!ready(selected)"
        class="btn text-blue-700"
        :to="{
          path: '/places/' + selected.id + '/edit',
          query: { day: day.localDate, hotel: 'edit' },
        }"
        >補上座標</RouterLink
      >
    </div>
    <p v-if="message" role="alert">
      {{ message
      }}<button
        v-if="code === 412"
        @click="
          () => {
            dialog?.close()
            emit('saved')
          }
        "
      >
        重新載入
      </button>
    </p>
    <div class="flex items-center justify-between mt-2">
      <button v-if="day.hotel" class="text-red-700" :disabled="busy" @click="save(true)">
        取消設定</button
      ><button
        class="primary ml-auto"
        :disabled="busy || !selected || !ready(selected)"
        @click="save()"
      >
        儲存旅館
      </button>
    </div>
  </dialog>
</template>
<style scoped>
.lodging,
.location,
.location span,
.search-hotel,
.edit-hotel {
  display: flex;
  align-items: center;
  gap: 10px;
}
.lodging {
  border-radius: 14px;
  margin-top: 14px;
  background: #edf5ff;
  color: #15386e;
  padding: 5px 12px;
}
.lodging.empty {
  background: #f6f8fb;
  justify-content: space-between;
}
.location {
  min-width: 0;
  flex: 1;
  text-align: left;
  justify-content: flex-start;
  padding: 4px;
}
.location > svg:last-child {
  margin-left: auto;
}
.lodging svg,
.hotel-dialog svg {
  flex: none;
  color: #1852c5;
}
.location span,
.hint,
.hotel-list span {
  font-size: 13px;
  color: #475569;
  font-weight: 500;
  gap: 5px;
}
.location span svg {
  width: 15px;
  height: 16px;
}
.lodging button,
.hotel-dialog button {
  min-height: 44px;
}
.edit-hotel {
  font-size: 14px;
  color: #154cbb;
  font-weight: 700;
  flex: none;
  padding: 4px;
}
.hotel-dialog {
  max-height: 90dvh;
  overflow: auto;
}
.search-hotel {
  margin: 14px 0 8px;
}
.hotel-list {
  max-height: 32dvh;
  overflow: auto;
}
.hotel-list button {
  width: 100%;
  text-align: left;
  justify-content: space-between;
  min-height: 56px;
}
.hotel-list button[aria-pressed='true'],
.selection {
  background: #edf5ff;
  color: #15386e;
}
.selection {
  padding: 10px;
  border-radius: 10px;
  overflow-wrap: anywhere;
}
@media (max-width: 420px) {
  .lodging {
    padding: 4px 6px;
    gap: 4px;
  }
  .location {
    gap: 6px;
  }
  .location > svg:last-child {
    display: none;
  }
  .hint,
  .location span {
    font-size: 12px;
  }
}
</style>
