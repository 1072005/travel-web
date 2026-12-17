<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import { board, type Member } from '@/features/itinerary/api/companions'
import { attempt } from '@/shared/api/http'
import {
  Search,
  Plus,
  MapPin,
  ShoppingBag,
  Hotel,
  Train,
  Utensils,
  Mountain,
  Shapes,
  LayoutList,
  ChevronLeft,
  ChevronRight,
  Ellipsis,
  Pencil,
} from '@lucide/vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuth } from '@/features/auth/stores/authStore'
import { categories, statuses, type Place } from '../schemas/placeSchema'
import { image } from '../api/placeApi'
import PlaceDetail from '../components/PlaceDetail.vue'
import { usePlaces } from '../composables/usePlaces'
const drawer = defineModel<boolean>('drawer')
const route = useRoute(),
  router = useRouter(),
  auth = useAuth()
const { items, selected, loading } = usePlaces()
const people = ref<Member[]>([])
onMounted(() => {
  if (auth.user)
    attempt(async () => {
      people.value = (await board()).people
    })
})
function editorName(alias: string) {
  return people.value.find((m) => m.alias === alias)?.displayName || '旅伴'
}
const page = computed(() => Number(route.query.page || 1))
const keyword = ref(String(route.query.keyword || ''))
watch(
  () => route.query.keyword,
  (k) => (keyword.value = String(k || '')),
)
const icons = [MapPin, Utensils, ShoppingBag, Hotel, Train, Mountain, Shapes]
const cover = (p: Place) => {
  const i = p.images.find((x) => x.isCover)
  return i ? image(p, i) : ''
}
const banner = computed(
  () => items.value.find((p) => p.data.category === '景點' && cover(p)) || items.value.find(cover),
)
function filter(values: Record<string, string | number | undefined>) {
  drawer.value = false
  router.push({ path: '/places', query: { ...route.query, page: undefined, ...values } })
}
function reload() {
  window.location.assign('/')
}
</script>
<template>
  <main class="workspace" :class="{ showDetail: route.params.id }">
    <button
      v-if="drawer"
      class="mobile overlay"
      aria-label="關閉導覽"
      @click="drawer = false"
    ></button>
    <aside :class="{ opened: drawer }">
      <img
        v-if="banner"
        class="w-full aspect-[1.55] rounded-xl object-cover"
        :src="cover(banner!)"
        alt="景點封面"
      />
      <RouterLink to="/" class="btn text-blue-700"><ChevronLeft />每日行程</RouterLink>
      <h2>共用景點</h2>
      <p>Travel Together</p>
      <nav class="border-y my-5 py-4">
        <button :class="{ active: !route.query.category }" @click="filter({ category: undefined })">
          <LayoutList />全部景點
        </button>
      </nav>
      <h3>景點分類</h3>
      <nav>
        <button
          v-for="(cat, index) in categories"
          :key="cat"
          :class="{ active: route.query.category === cat }"
          @click="filter({ category: cat })"
        >
          <component :is="icons[index]" />{{ cat }}
        </button>
      </nav>
    </aside>
    <Teleport v-if="selected" to="#context"
      ><span class="truncate max-w-72">{{ selected.data.name }}</span
      ><RouterLink
        v-if="auth.user"
        :to="'/places/' + selected.id + '/edit'"
        aria-label="修改景點標題"
        ><Pencil :size="16" /></RouterLink
      ><span class="text-sm text-slate-600 font-normal"
        >更新於 {{ new Date(selected.updatedAt).toLocaleString('zh-TW') }}</span
      ></Teleport
    >
    <section class="listing">
      <div class="flex items-center justify-between gap-2 mb-4">
        <h1>{{ route.query.category || '景點清單' }}</h1>
        <RouterLink v-if="auth.user" class="primary" to="/places/new"><Plus />新增地點</RouterLink>
      </div>
      <form
        class="flex gap-2 mb-4"
        @submit.prevent="filter({ keyword: keyword.trim() || undefined })"
      >
        <div class="flex grow relative">
          <input
            v-model="keyword"
            class="pr-12"
            aria-label="搜尋景點"
            placeholder="搜尋名稱、地址或說明"
            type="search"
            @search="filter({ keyword: keyword || undefined })"
          /><button class="absolute right-0" aria-label="搜尋"><Search /></button>
        </div>
        <select
          aria-label="狀態"
          :value="route.query.status || ''"
          @change="filter({ status: ($event.target as HTMLSelectElement).value || undefined })"
        >
          <option value="">全部狀態</option>
          <option v-for="(label, k) in statuses" :key="k" :value="k">{{ label }}</option>
        </select>
      </form>
      <p v-if="loading">載入中…</p>
      <p v-else-if="!items.length" class="py-10 text-center">目前沒有符合的景點</p>
      <ol v-else class="border-t pt-3">
        <li v-for="(p, i) in items" :key="p.id" class="row">
          <span class="number">{{ (page - 1) * 20 + i + 1 }}</span>
          <RouterLink
            :to="{ path: '/places/' + p.id, query: route.query }"
            :class="{ active: p.id === selected?.id }"
            class="entry"
          >
            <img v-if="cover(p)" :src="cover(p)" :alt="p.data.name" />
            <div v-else class="placeholder">
              <component :is="icons[categories.indexOf(p.data.category)]" :size="30" />
            </div>
            <div class="min-w-0 grow">
              <small>{{ p.data.category }} · {{ statuses[p.data.status] }}</small>
              <h2 class="truncate">{{ p.data.name }}</h2>
              <p class="truncate">{{ p.data.description || p.data.address || '尚無說明' }}</p>
            </div>
            <span
              v-if="auth.user && p.editor"
              class="desktop text-xs text-slate-600"
              :title="'最後編輯者 ' + editorName(p.editor)"
              >編輯者<br />{{ editorName(p.editor) }}</span
            ><ChevronRight v-if="!auth.user" class="desktop" />
          </RouterLink>
          <RouterLink
            v-if="auth.user"
            :to="'/places/' + p.id + '/edit'"
            class="btn"
            :aria-label="'編輯' + p.data.name"
            ><Ellipsis
          /></RouterLink>
        </li>
      </ol>
      <div class="flex justify-between">
        <button v-if="page > 1" @click="filter({ page: page - 1 })">上一頁</button
        ><button v-if="items.length === 20" @click="filter({ page: page + 1 })">下一頁</button>
      </div>
    </section>
    <section class="right">
      <RouterLink class="mobile btn mb-4" :to="{ path: '/places', query: route.query }"
        ><ChevronLeft />返回清單</RouterLink
      >
      <PlaceDetail v-if="selected" :place="selected" @deleted="reload" />
      <p v-else class="mt-12 text-center">選擇景點查看詳細資訊</p>
    </section>
  </main>
</template>
