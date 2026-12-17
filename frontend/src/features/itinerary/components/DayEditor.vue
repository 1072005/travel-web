<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { X } from '@lucide/vue'
import { list, get } from '@/features/places/api/placeApi'
import type { Place } from '@/features/places/schemas/placeSchema'
import { attempt, message, code } from '@/shared/api/http'
import { saveDay, type Day } from '../api/days'
const props = defineProps<{ day: Day; dates: string[]; index?: number; add?: string }>()
const emit = defineEmits<{ close: []; done: [date: string, index: number] }>()
const dialog = ref<HTMLDialogElement>(),
  busy = ref(false)
const item = props.index === undefined ? undefined : props.day.items[props.index]
const title = ref(props.day.title),
  date = ref(props.day.localDate),
  start = ref(item?.startTime.slice(0, 5) || '09:00'),
  end = ref(item?.endTime.slice(0, 5) || '10:00'),
  note = ref(item?.note || '')
const matches = ref<Place[]>([]),
  chosen = ref<Place | undefined>(item?.place),
  query = ref('')
function search() {
  attempt(async () => {
    matches.value = await list({ keyword: query.value, size: 100 })
  })
}
onMounted(() => {
  dialog.value?.showModal()
  if (props.index !== undefined) {
    if (props.add)
      attempt(async () => {
        chosen.value = await get(props.add!)
      })
    else if (!item) search()
  }
})
async function submit(remove = false) {
  if (busy.value) return
  if (!props.day.version && props.dates.includes(date.value)) {
    message.value = '這一天已有行程，請選擇其他日期'
    return
  }
  if (
    remove &&
    !confirm(item ? '從行程移除這一站？景點仍會保留。' : '刪除這一天及當日安排？景點仍會保留。')
  )
    return
  const items = props.day.items.slice()
  let position = 0
  if (props.index !== undefined) {
    if (remove) items.splice(props.index, 1)
    else {
      if (!chosen.value || start.value >= end.value) {
        message.value = '請選擇景點並確認結束時間晚於開始時間'
        return
      }
      const stop = {
        place: chosen.value,
        note: note.value,
        startTime: start.value,
        endTime: end.value,
      }
      items.splice(props.index, item ? 1 : 0, stop)
      items.sort((a, b) => a.startTime.localeCompare(b.startTime))
      position = items.indexOf(stop)
    }
  }
  busy.value = true
  await attempt(async () => {
    await saveDay(
      { ...props.day, title: title.value, localDate: date.value, items },
      remove && props.index === undefined,
    )
    emit('done', date.value, position)
  })
  busy.value = false
}
</script>
<template>
  <dialog ref="dialog" class="day-editor" @cancel.prevent="emit('close')">
    <form class="grid gap-4" @submit.prevent="submit()">
      <div class="flex justify-between items-center">
        <h2>
          {{
            index === undefined
              ? day.version
                ? '編輯日期標題'
                : '新增日期'
              : item
                ? '編輯這一站'
                : '加入行程'
          }}
        </h2>
        <button type="button" aria-label="關閉視窗" @click="emit('close')"><X /></button>
      </div>
      <template v-if="index === undefined">
        <label>日期<input v-model="date" :disabled="!!day.version" required type="date" /></label>
        <label>當日標題<input v-model.trim="title" maxlength="120" required /></label>
      </template>
      <template v-else>
        <div v-if="chosen" class="flex justify-between items-center">
          <b>{{ chosen.data.name }}</b><button
            type="button"
            @click="
              () => {
                chosen = undefined
                search()
              }
            "
          >
            更換景點
          </button>
        </div>
        <template v-else>
          <div class="flex gap-2">
            <input
              v-model="query"
              aria-label="搜尋現有景點"
              placeholder="搜尋現有景點"
              @keydown.enter.prevent="search"
            /><button type="button" class="shrink-0" @click="search">搜尋</button>
          </div>
          <div class="grid max-h-44 overflow-auto">
            <button
              v-for="place in matches"
              :key="place.id"
              class="justify-start"
              type="button"
              @click="chosen = place"
            >
              {{ place.data.name }}
            </button>
          </div>
          <RouterLink class="text-blue-700" :to="{ path: '/places/new', query: { day: date } }"
            >＋ 建立新景點</RouterLink
          >
        </template>
        <div class="grid grid-cols-2 gap-2">
          <label>開始時間<input v-model="start" type="time" required /></label
          ><label>結束時間<input v-model="end" type="time" required /></label>
        </div>
        <label>交通與備註<input v-model="note" maxlength="500" /></label>
        <RouterLink v-if="chosen" class="text-blue-700" :to="'/places/' + chosen.id + '/edit'"
          >編輯景點、座標與相簿</RouterLink
        >
      </template>
      <p v-if="message" role="alert">
        {{ message
        }}<button v-if="code === 412" type="button" @click="emit('done', date, 0)">
          捨棄草稿並重新載入
        </button>
      </p>
      <div class="flex justify-between">
        <button class="primary" :disabled="busy">儲存行程</button
        ><button
          v-if="item || (index === undefined && day.version)"
          type="button"
          class="text-red-700"
          :disabled="busy"
          @click="submit(true)"
        >
          {{ item ? '移除這一站' : '刪除日期' }}
        </button>
      </div>
    </form>
  </dialog>
</template>
