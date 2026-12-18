<script setup lang="ts">
import { ref, computed, onMounted, nextTick, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import {
  Calendar,
  Trash2,
  Users,
  Plus,
  Pencil,
  Ellipsis,
  MapPin,
  ChevronUp,
  ChevronDown,
  Map,
  List,
  UserPlus,
} from '@lucide/vue'
import { useAuth } from '@/features/auth/stores/authStore'
import { attempt, message } from '@/shared/api/http'
import { loadDays, saveDay, move, time, photo, type Day, dateLabel } from '../api/days'
import { usePlanning } from '../api/planning'
import SlotCard from '../components/SlotCard.vue'
import RouteChooser from '../components/RouteChooser.vue'
import PeoplePanel from '../components/PeoplePanel.vue'
import PortraitBadge from '../components/PortraitBadge.vue'
import { board, rename, type Board } from '../api/companions'
import RouteMap from '../components/RouteMap.vue'
import DayHotel from '../components/DayHotel.vue'
import DayEditor from '../components/DayEditor.vue'
import '../itinerary.css'
const auth = useAuth(),
  route = useRoute(),
  router = useRouter()
const drawer = defineModel<boolean>('drawer')
const days = ref<Day[]>([]),
  title = ref(''),
  googleKey = ref(''),
  loading = ref(true),
  active = ref(0),
  mapOpen = ref(false),
  saving = ref(false)
const current = computed(
  () => days.value.find((d) => d.localDate === route.query.day) || days.value[0],
)
const { plan, slots, change, refresh, mode, compare, primary, secondary, focus, mapKey } =
  usePlanning(current, days, saving)
const hidden = ref('')
watch([compare, mode], () => (hidden.value = ''))
const routeStops = computed(
  () =>
    new globalThis.Map(
      plan.value?.routes.find((r) => r.key === mode.value)?.stops.map((s) => [s.slotId, s]),
    ),
)
const expanded = ref('')
const previousHotel = computed(
  () =>
    days.value.find(
      (d) => Date.parse(current.value?.localDate || '') - Date.parse(d.localDate) === 86400000,
    )?.hotel,
)
const hotelIndex = computed(() =>
  primary.value.findIndex(
    (s) =>
      s.place.id === current.value?.hotel?.id &&
      s.hotelLeg !== 'return' &&
      (s.hotelLeg !== 'start' || primary.value.at(-1)?.hotelLeg === 'return'),
  ),
)
async function reloadHotel() {
  const date = current.value!.localDate
  await load(date)
  if (current.value?.localDate === date && current.value.hotel) active.value = -1
}
function locateHotel(fromMap = false) {
  if (hotelIndex.value < 0) return
  const real =
    current.value?.items.findIndex((s) => s.slotId === primary.value[hotelIndex.value]?.slotId) ??
    -1
  pick(real, fromMap)
  if (fromMap && real === -1)
    document.querySelector('.lodging')?.scrollIntoView({ block: 'nearest' })
}
const currentPin = computed(() =>
  active.value === -1
    ? hotelIndex.value
    : primary.value.findIndex((s) => s.slotId === current.value?.items[active.value]?.slotId),
)
const activeSlot = computed(() => slots.value.get(primary.value[currentPin.value]?.slotId || ''))
const pinOption = computed(() =>
  activeSlot.value?.options.find((o) => o.place.id === primary.value[currentPin.value]?.place.id),
)
function preview(i: number, id?: string) {
  const s = current.value!.items[i]
  focus.value =
    id || !primary.value.some((p) => p.slotId === s.slotId)
      ? { slot: s.slotId!, id: id || s.slotId! }
      : undefined
  pick(i)
}
function showProposal(i: number) {
  edit(current.value!, current.value!.items.length, undefined, current.value!.items[i].slotId)
}
const all = computed(() => days.value.flatMap((d) => d.items))
const banner = computed(
  () =>
    all.value.find((s) => s.place.data.category === '景點' && photo(s.place)) ||
    all.value.find((s) => photo(s.place)),
)
const modal = ref<{ day: Day; index?: number; add?: string; proposal?: string }>()
const tools = ref<HTMLDialogElement>(),
  tool = ref('')
const last = computed(() => info.value.lastEdit)
const info = ref<Board>({ title: null, version: '', people: [], editors: [], lastEdit: null })
const editors = computed(() => info.value.editors.flatMap((alias) => byEditor(alias) ?? []))
const newTitle = ref('')
function byEditor(alias?: string | null) {
  return info.value.people.find((m) => m.alias === alias)
}
function changeTitle() {
  attempt(async () => {
    await rename(newTitle.value, info.value.version)
    info.value = await board()
    title.value = info.value.title!
    tools.value?.close()
  })
}
function open(name: string) {
  message.value = ''
  newTitle.value = title.value
  tool.value = name
  drawer.value = false
  tools.value?.showModal()
}
function edit(day: Day, index?: number, add?: string, proposal?: string) {
  message.value = ''
  modal.value = { day, index, add, proposal }
  drawer.value = false
}
async function deleteDay(day: Day) {
  if (saving.value || !auth.user) return
  if (
    !confirm(
      `確定刪除 ${day.localDate}「${day.title}」及當天 ${day.items.length} 站行程？景點資料會保留。`,
    )
  )
    return
  saving.value = true
  drawer.value = false
  mapOpen.value = false
  try {
    await attempt(async () => {
      await saveDay(day, true)
      await load(day.localDate)
    })
  } finally {
    saving.value = false
  }
}
function newDay() {
  mapOpen.value = false
  const date = new Date(days.value.at(-1)?.localDate || new Date())
  if (days.value.length) date.setUTCDate(date.getUTCDate() + 1)
  edit({
    localDate: date.toISOString().slice(0, 10),
    title: '',
    items: [],
    version: '',
    updatedAt: '',
  })
}
async function selectDay(day: Day) {
  drawer.value = false
  active.value = 0
  await router.push({ path: '/', query: { day: day.localDate } })
}
async function load(date?: string, i = 0) {
  await attempt(async () => {
    const previousIndex = days.value.findIndex((d) => d.localDate === date)
    const [result, members] = await Promise.all([loadDays(), board()])
    info.value = members
    days.value = result.days
    title.value = info.value.title || result.title
    googleKey.value = result.googleKey
    if (date)
      await router.replace({
        path: '/',
        query: {
          day:
            days.value.find((d) => d.localDate === date)?.localDate ??
            days.value[Math.min(previousIndex, days.value.length - 1)]?.localDate,
        },
      })
    active.value = Math.min(i, Math.max(0, (current.value?.items.length || 1) - 1))
    modal.value = undefined
    if (date) await refresh()
  })
  loading.value = false
}
async function reorder(i: number, by: number) {
  if (saving.value) return
  saving.value = true
  await attempt(async () => {
    const d = move(current.value, i, by)
    await saveDay(d)
    await load(d.localDate, i + by)
  })
  saving.value = false
  await refresh()
}
function pick(i: number, fromMap = false) {
  active.value = i
  if (fromMap) document.getElementById('stop-' + i)?.scrollIntoView({ block: 'nearest' })
  else if (window.matchMedia('(max-width:1000px)').matches) mapOpen.value = true
}
watch(
  () => route.query.day,
  () => (active.value = 0),
)
onMounted(async () => {
  await load()
  if (route.query.intent === 'new-day' && auth.user) {
    newDay()
    await router.replace({ path: '/', query: { day: route.query.day } })
  } else if (route.query.intent && auth.user && current.value) {
    const intent = String(route.query.intent)
    if (intent === 'rename') open('旅程名稱')
    else if (intent === 'new') edit(current.value, current.value.items.length)
    else if (/^\d+$/.test(intent) && current.value.items[Number(intent)])
      edit(current.value, Number(intent))
    await router.replace({ path: '/', query: { day: current.value.localDate } })
  }
  if (route.query.add && current.value && auth.user) {
    edit(
      current.value,
      current.value.items.length,
      String(route.query.add),
      String(route.query.proposal || ''),
    )
    await router.replace({ path: '/', query: { day: current.value.localDate } })
  }
  if (!route.query.day && current.value?.items.length > 2) active.value = 2
  await nextTick()
})
</script>
<template>
  <main class="workspace plan" :class="{ showDetail: mapOpen }">
    <Teleport to="#context"
      ><span class="truncate">{{ title }}</span
      ><button
        aria-label="編輯旅程名稱"
        @click="
          auth.user
            ? open('旅程名稱')
            : router.push({ path: '/login', query: { intent: 'rename', day: current?.localDate } })
        "
      >
        <Pencil /></button
    ></Teleport>
    <Teleport to="#companions">
      <span v-if="last" class="desktop text-slate-600 text-sm"
        >最後更新：{{
          new Date(last).toLocaleString('zh-TW', {
            hour12: false,
            hour: '2-digit',
            minute: '2-digit',
          })
        }}</span
      >
      <button
        v-if="editors.length"
        class="desktop stack"
        aria-label="查看編輯者"
        @click="open('編輯者')"
      >
        <PortraitBadge v-for="m in editors.slice(0, 3)" :key="m.alias" :member="m" />
        <span v-if="editors.length > 3" class="portrait">+{{ editors.length - 3 }}</span>
      </button>
      <button class="desktop border-l" @click="open('邀請旅伴')"><UserPlus />邀請</button></Teleport
    >
    <button
      v-if="drawer"
      class="mobile overlay"
      aria-label="關閉導覽"
      @click="drawer = false"
    ></button>
    <aside :class="{ opened: drawer }">
      <img
        v-if="banner"
        :src="photo(banner.place)"
        alt="旅程封面"
        class="w-full aspect-[1.55] rounded-xl object-cover"
      />
      <h2>{{ title.replace(/^日本/, '').replace(/\s*\d+\s*天\s*\d+\s*夜/, '') }}</h2>
      <p v-if="days.length">
        {{ days[0].localDate.replaceAll('-', '.') }} –
        {{ days.at(-1)!.localDate.slice(5).replace('-', '.') }}
      </p>
      <nav class="border-b my-4 pb-3">
        <button @click="open('行程摘要')"><Calendar />行程摘要</button
        ><button @click="open('旅伴管理')">
          <Users />旅伴管理<span class="count">{{ info.people.length }}</span>
        </button>
      </nav>
      <div class="flex justify-between items-center">
        <h3>每日行程</h3>
        <button v-if="auth.user" class="day-action" @click="newDay"><Plus />新增日期</button>
        <RouterLink
          v-else
          class="day-action"
          :to="{ path: '/login', query: { intent: 'new-day', day: current?.localDate } }"
          ><Plus />登入新增日期</RouterLink
        >
      </div>
      <nav class="dates">
        <button
          v-for="(d, n) in days"
          :key="d.localDate"
          :class="{ active: d === current }"
          @click="selectDay(d)"
        >
          <b>第 {{ n + 1 }} 天</b><span>{{ dateLabel(d.localDate) }}</span>
        </button>
      </nav>
      <button
        v-if="auth.user && current"
        class="day-action delete-day"
        :disabled="saving"
        @click="deleteDay(current)"
      >
        <Trash2 />刪除 {{ Number(current.localDate.slice(5, 7)) }}/{{
          Number(current.localDate.slice(8))
        }}
        當日行程
      </button>
    </aside>
    <section class="listing">
      <p v-if="loading">載入中…</p>
      <template v-else-if="current">
        <div class="plan-title flex items-center gap-2 justify-between border-b">
          <div class="min-w-0">
            <div class="flex items-center gap-3">
              <h1>
                {{ Number(current.localDate.slice(5, 7)) }} 月
                {{ Number(current.localDate.slice(8)) }} 日
              </h1>
              <span class="text-slate-500">{{
                new Date(current.localDate + 'T12:00:00').toLocaleDateString('zh-TW', {
                  weekday: 'long',
                })
              }}</span>
            </div>
            <h2>
              {{ current.title
              }}<button v-if="auth.user" aria-label="編輯當日標題" @click="edit(current)">
                <Pencil />
              </button>
            </h2>
          </div>
          <button
            v-if="auth.user"
            class="primary shrink-0"
            @click="edit(current, current.items.length)"
          >
            <Plus />{{ current.items.length ? '新增時段' : '新增地點' }}
          </button>
          <RouterLink
            v-else
            class="primary shrink-0"
            :to="{ path: '/login', query: { day: current.localDate, intent: 'new' } }"
            title="登入後新增地點"
            ><Plus />{{ current.items.length ? '新增時段' : '新增地點' }}</RouterLink
          ><button class="mobile" @click="mapOpen = true"><Map />地圖</button>
        </div>
        <DayHotel
          :key="current.localDate"
          :day="current"
          :previous="previousHotel"
          @saved="reloadHotel"
          @locate="locateHotel()"
        />
        <p v-if="!current.items.length" class="py-10 text-center">這天還沒有安排景點</p>
        <ol class="pt-4">
          <li
            v-for="(stop, i) in current.items"
            :id="'stop-' + i"
            :key="stop.slotId || i"
            class="row"
          >
            <span class="number">{{ i + 1 }}</span>
            <SlotCard
              v-if="
                stop.slotId &&
                slots.has(stop.slotId) &&
                (slots.get(stop.slotId)!.options.length > 1 ||
                  slots.get(stop.slotId)!.finalId ||
                  slots.get(stop.slotId)!.pendingVote ||
                  expanded === stop.slotId)
              "
              v-bind="{ slot: slots.get(stop.slotId)! }"
              :route-id="routeStops.get(stop.slotId)?.candidateId"
              :source="routeStops.get(stop.slotId)?.source"
              :busy="saving"
              :people="info.people"
              :date="current.localDate"
              @preview="preview(i, $event)"
              @close="expanded = ''"
              @change="change"
              @add="showProposal(i)"
            />
            <div v-else class="entry" :class="{ active: i === active }">
              <button class="stop-main" :aria-pressed="i === active" @click="preview(i)">
                <img
                  v-if="photo(stop.place)"
                  :src="photo(stop.place)"
                  :alt="stop.place.data.name"
                />
                <div v-else class="placeholder"><MapPin /></div>
                <div class="min-w-0 grow">
                  <small
                    >{{ time(stop) }}
                    <template v-if="plan && stop.slotId && !routeStops.has(stop.slotId)"
                      >· 跳過</template
                    ><template v-else-if="stop.slotId && slots.get(stop.slotId)?.options[0]?.votes">
                      · {{ slots.get(stop.slotId)?.options[0].votes }} 票</template
                    ></small
                  >
                  <h2 class="truncate">{{ stop.place.data.name }}</h2>
                  <p class="truncate">
                    {{ stop.note || stop.place.data.description || stop.place.data.address }}
                  </p>
                </div>
              </button>
              <div class="controls">
                <button
                  class="offer"
                  v-if="auth.user && stop.slotId"
                  :aria-label="'第 ' + (i + 1) + ' 站提議其他景點'"
                  @click="expanded = stop.slotId"
                >
                  <Plus />提案
                </button>
                <PortraitBadge
                  v-if="byEditor(stop.place.editor)"
                  :member="byEditor(stop.place.editor)!"
                />
                <RouterLink
                  v-if="!auth.user"
                  class="guest-edit btn"
                  aria-label="登入編輯行程"
                  :to="{ path: '/login', query: { day: current.localDate, intent: i } }"
                  ><Pencil
                /></RouterLink>
                <template v-if="auth.user"
                  ><button
                    v-if="i > 0"
                    class="arrange"
                    :aria-label="'前移第 ' + (i + 1) + ' 站'"
                    @click="reorder(i, -1)"
                  >
                    <ChevronUp />
                  </button>
                  <button
                    v-if="i + 1 < current.items.length"
                    class="arrange"
                    :aria-label="'後移第 ' + (i + 1) + ' 站'"
                    @click="reorder(i, 1)"
                  >
                    <ChevronDown />
                  </button>
                  <button :aria-label="'編輯第 ' + (i + 1) + ' 站'" @click="edit(current, i)">
                    <Pencil /></button
                ></template>
                <RouterLink
                  class="btn"
                  :aria-label="'查看' + stop.place.data.name"
                  :to="'/places/' + stop.place.id"
                  ><Ellipsis
                /></RouterLink>
              </div>
            </div>
          </li>
        </ol>
      </template>
      <div v-else class="grid gap-4 justify-items-start">
        <h1>每日行程</h1>
        <p>尚未安排日期</p>
        <template v-if="auth.user"
          ><button class="primary" @click="newDay">建立第一天</button
          ><RouterLink to="/places/new">新增地點</RouterLink></template
        ><RouterLink v-else class="primary" to="/login?intent=new-day">登入建立第一天</RouterLink
        ><RouterLink to="/places">瀏覽共用景點</RouterLink>
      </div>
    </section>
    <section class="right map-panel">
      <button class="mobile back" @click="mapOpen = false"><List />返回行程</button>
      <RouteMap
        v-if="current"
        :key="mapKey + hidden"
        :hotel-id="current.hotel?.id"
        :active="currentPin"
        :items="hidden === 'main' ? [] : primary"
        :comparison="hidden === 'second' ? [] : secondary"
        :google-key="googleKey"
        @pick="
          primary[$event].hotelLeg
            ? locateHotel(true)
            : pick(
                current.items.findIndex((s) => s.slotId === primary[$event].slotId),
                true,
              )
        "
        ><button
          class="mobile quick-vote"
          v-if="hidden !== 'main' && auth.user && activeSlot && pinOption && !activeSlot.finalId"
          :disabled="saving"
          @click="
            change({
              action: 'vote',
              slotId: activeSlot.id,
              candidateId: activeSlot.myVote === pinOption.id ? null : pinOption.id,
              version: activeSlot.voteVersion,
            })
          "
        >
          {{ activeSlot.myVote === pinOption.id ? '收回' : '投票' }} · {{ pinOption.votes }}
        </button></RouteMap
      >
      <RouteChooser
        v-if="plan"
        :plan="plan"
        :people="info.people"
        v-model:mode="mode"
        v-model:compare="compare"
        v-model:hidden="hidden"
        :temporary="!!focus"
        @reset="focus = undefined"
      />
    </section>
    <button v-if="message && !modal" class="plan-error" role="alert" @click="message = ''">
      {{ message }} ×</button
    ><DayEditor
      v-if="modal"
      :dates="days.map((d) => d.localDate)"
      v-bind="modal"
      @close="modal = undefined"
      @done="load"
    />
    <dialog ref="tools" class="day-editor">
      <div class="flex justify-between items-center mb-4">
        <h2>{{ tool }}</h2>
        <button @click="tools?.close()">關閉</button>
      </div>
      <template v-if="tool === '行程摘要'"
        ><p>{{ days.length }} 天 · {{ all.length }} 站</p>
        <button
          v-for="day in days"
          :key="day.localDate"
          class="w-full justify-between"
          @click="
            () => {
              tools?.close()
              selectDay(day)
            }
          "
        >
          {{ day.localDate }} {{ day.title }} · {{ day.items.length }} 站
        </button></template
      >
      <form v-if="tool === '旅程名稱'" class="grid gap-3" @submit.prevent="changeTitle">
        <label>旅程標題<input v-model.trim="newTitle" maxlength="100" required /></label
        ><button class="primary">儲存名稱</button>
        <p>{{ message }}</p>
      </form>
      <div v-if="tool === '編輯者'" class="grid gap-2">
        <div
          v-for="person in editors"
          :key="person.alias"
          class="flex items-center gap-2 break-all"
        >
          <PortraitBadge :member="person" />{{ person.displayName || '旅伴' }}
        </div>
        {{ editors.length }} 位編輯者
      </div>
      <PeoplePanel v-if="tool.includes('旅伴')" :key="tool" :people="info.people" />
    </dialog>
  </main>
</template>
