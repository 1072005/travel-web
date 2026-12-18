<script setup lang="ts">
import { http } from '@/shared/api/http'
import { ref, computed, watch } from 'vue'
import { Share2, GitFork, ChevronDown, Check, Trophy, User, Lock } from '@lucide/vue'
import type { Plan } from '../api/planning'
import type { Member } from '../api/companions'
import PortraitBadge from './PortraitBadge.vue'
const props = defineProps<{ plan: Plan; people: Member[]; temporary: boolean }>()
const emit = defineEmits<{ reset: [] }>()
const mode = defineModel<string>('mode', { required: true }),
  compare = defineModel<string>('compare', { required: true })
const hidden = defineModel<string>('hidden', { required: true })
const open = ref('')
function select(key: string) {
  if (open.value === 'main') mode.value = key
  else compare.value = key
  emit('reset')
  open.value = ''
}
function route(key: string) {
  return props.plan.routes.find((r) => r.key === key)
}
type Estimate = {
  source: string
  km?: number
  minutes?: number
  legs: { from: number; to: number; tooShort: boolean }[]
}
const results = ref<Record<string, string>>({})
const calculating = ref(false)
let generation = 0
watch([mode, compare, () => props.plan.date, () => props.plan.version], () => {
  generation++
  results.value = {}
  calculating.value = false
})
async function estimate() {
  if (!confirm('將兩條路線的景點座標交給 OSRM 估算開車距離與時間？')) return
  const n = ++generation
  calculating.value = true
  try {
    for (const key of [mode.value, compare.value]) {
      const { data } = await http.post<Estimate>(
        'planning/' + props.plan.date + '/estimate',
        null,
        { params: { key } },
      )
      if (n !== generation) return
      results.value[key] =
        data.km == null
          ? data.source
          : data.km +
            ' km · 約 ' +
            data.minutes +
            ' 分鐘 ' +
            data.legs
              .filter((l) => l.tooShort)
              .map((l) => l.from + '→' + l.to + ' 站時間不足')
              .join('、')
    }
  } catch {
    if (n === generation) results.value[mode.value] = '道路查詢失敗，地圖顯示示意線'
  } finally {
    if (n === generation) calculating.value = false
  }
}
const diff = computed(() =>
  props.plan.slots.flatMap((s) => {
    function name(key: string) {
      return (
        s.options.find(
          (o) => o.id === route(key)?.stops.find((t) => t.slotId === s.id)?.candidateId,
        )?.place.data.name || '跳過'
      )
    }
    const a = name(mode.value),
      b = name(compare.value)
    return a === b ? [] : [s.start.slice(0, 5) + ' ' + a + ' ／ ' + b]
  }),
)
</script>
<template>
  <div
    class="chooser"
    @keydown.esc="open = ''"
    @focusout="
      !($event.currentTarget as HTMLElement).contains($event.relatedTarget as Node) && (open = '')
    "
  >
    <button @click="open = open === 'main' ? '' : 'main'" :aria-expanded="open === 'main'">
      <Share2 /><span class="truncate">{{ route(mode)?.label }}</span
      ><ChevronDown />
    </button>
    <button @click="open = open === 'second' ? '' : 'second'" :aria-expanded="open === 'second'">
      <GitFork />比較路線
    </button>
    <div v-if="open" class="choices" :class="{ second: open === 'second' }">
      <button v-if="open === 'second' && compare" @click="select('')">結束比較</button>
      <template v-for="r in plan.routes" :key="r.key">
        <button v-if="open === 'main' || r.key !== mode" @click="select(r.key)">
          <Trophy v-if="r.key === 'preview'" class="text-amber-500" /><Lock
            v-else-if="r.key === 'final'"
          /><PortraitBadge
            v-else-if="r.key !== plan.me && people.find((m) => m.alias === r.key)"
            :member="people.find((m) => m.alias === r.key)!"
          /><User v-else /> <span class="truncate">{{ r.label }}</span><Check
            v-if="r.key === (open === 'main' ? mode : compare)"
            class="ml-auto text-blue-600"
          /></button
      ></template>
    </div>
    <button v-else-if="temporary" class="changes" @click="emit('reset')">
      預覽景點 · 返回路線
    </button>
    <details v-else-if="compare" class="changes">
      <summary>
        <b class="text-blue-700">{{ route(mode)?.label }}</b> ／
        <b class="text-orange-700">{{ route(compare)?.label }}</b> · {{ diff.length }} 處不同
      </summary>
      <div v-for="k in [mode, compare]" :key="k" class="flex items-center justify-between">
        <b
          >{{ route(k)?.label }} · {{ route(k)?.stops.length }} 站
          <span class="block">{{ results[k] }}</span></b
        ><button
          @click="
            hidden =
              hidden === (k === mode ? 'main' : 'second') ? '' : k === mode ? 'main' : 'second'
          "
        >
          {{ hidden === (k === mode ? 'main' : 'second') ? '顯示' : '隱藏' }}
        </button>
      </div>
      <button :disabled="calculating" @click="estimate">
        {{ calculating ? '計算中…' : '估算開車距離與時間' }}
      </button>
      <p v-for="d in diff" :key="d">{{ d }}</p>
      <button @click="compare = ''">結束比較</button>
    </details>
  </div>
</template>
<style>
.plan .chooser {
  position: absolute;
  top: 26px;
  left: 4%;
  z-index: 5;
  display: flex;
  gap: 12px;
  max-width: 78%;
  font-weight: 700;
}
.chooser > button,
.choices,
.changes {
  background: white;
  box-shadow: 0 3px 13px #13213e32;
  border-radius: 11px;
}
.chooser > button {
  padding: 0 14px;
  min-height: 46px;
  min-width: 0;
}
.chooser > button:nth-child(2) {
  flex: none;
}
.chooser > button:first-child svg:first-child {
  color: #1352ed;
}
.choices,
.changes {
  position: absolute;
  top: calc(100% + 8px);
  width: 210px;
  padding: 5px;
  max-height: 42vh;
  overflow: auto;
}
.choices.second {
  right: 0;
}
.choices button {
  width: 100%;
  justify-content: flex-start;
  min-height: 44px;
}
.choices .portrait {
  width: 28px;
  height: 28px;
  font-size: 12px;
}
.changes {
  width: max-content;
  max-width: 85vw;
  padding: 9px;
  font-weight: 500;
  font-size: 13px;
}
.changes summary {
  cursor: pointer;
}
.plan .map-find {
  left: auto;
  right: 4%;
  width: 48px;
  overflow: hidden;
  z-index: 6;
}
.plan .map-find > div:first-child {
  padding: 0 13px;
  position: relative;
}
.plan .map-find input {
  height: 46px;
}
.plan .map-find:not(:focus-within) input {
  position: absolute;
  inset: 0;
  opacity: 0;
  cursor: pointer;
}
.plan .map-find:focus-within {
  width: 92%;
}
.plan .map-find:has(input:not(:placeholder-shown)) {
  width: 92%;
}
.compare-pin {
  background: #ce5100;
  color: white;
  width: 24px;
  height: 24px;
  display: grid;
  place-items: center;
  font-weight: bold;
  border-radius: 50%;
  border: 2px solid white;
}
.plan .offer {
  color: #1455dd;
  font-size: 13px;
  gap: 0;
}
.plan .offer svg {
  width: 14px;
}
.plan-error {
  position: fixed;
  bottom: 24px;
  left: 50%;
  transform: translateX(-50%);
  background: #882431;
  color: white;
  z-index: 100;
}
.plan .quick-vote {
  position: absolute;
  bottom: 105px;
  left: 12px;
  z-index: 4;
  background: #1156eb;
  color: white;
  min-height: 44px;
}
@media (max-width: 1000px) {
  .plan .chooser {
    top: 10px;
    left: 8px;
    max-width: calc(100% - 168px);
    gap: 4px;
    font-size: 13px;
  }
  .chooser > button {
    padding: 0 6px;
    gap: 2px;
  }
  .chooser > button svg:first-child {
    display: none;
  }
  .plan .map-find {
    right: 112px;
    width: 42px;
  }
  .plan .map-find:focus-within,
  .plan .map-find:has(input:not(:placeholder-shown)) {
    width: calc(100% - 122px);
  }
  .choices.second {
    right: auto;
    left: 0;
  }
  .plan .controls .offer {
    min-height: 44px;
  }
}
.plan .row:has(.group-card) .number {
  align-self: flex-start;
  margin-top: 17px;
}
.plan .row:has(.group-card):before {
  top: 29px;
  height: calc(100% + 46px);
}
.plan .listing ol:has(.group-card) {
  padding-top: 4px;
}
@media (max-width: 1000px) {
  .plan .map-panel .back {
    width: 98px;
    padding: 0;
    min-height: 46px;
    font-size: 14px;
  }
  .plan .map-find {
    width: 44px;
    right: 113px;
  }
  .plan .chooser {
    max-width: calc(100% - 170px);
  }
  .plan .chooser .changes {
    position: fixed;
    top: auto;
    left: 10px;
    bottom: 126px;
    max-width: calc(100vw - 20px);
    max-height: 50vh;
    overflow: auto;
  }
  .plan .chooser .changes:not([open]) {
    bottom: 74px;
    left: 68px;
    max-width: calc(100vw - 125px);
    min-height: 44px;
    line-height: 26px;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .changes summary {
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .plan .map-panel .quick-vote {
    position: static;
    padding: 4px 7px;
    font-size: 13px;
    flex: none;
  }
  .plan .pin-card:has(.quick-vote) {
    gap: 6px;
  }
  .plan .pin-card:has(.quick-vote) img {
    width: 55px;
  }
  .plan .map-actions .overview {
    min-height: 44px;
  }
  .plan .map-panel:has(.changes[open]) .quick-vote {
    display: none;
  }
  .plan .controls .offer {
    min-width: 44px;
  }
}
@media (min-width: 1001px) {
  .plan .map-panel:has(.choices) .pin-card {
    left: auto !important;
    right: 10px;
    transform: none;
    top: 27% !important;
    width: min(300px, 48%);
  }
  .plan .map-panel:has(.choices) .pin-card:after {
    display: none;
  }
}
.plan .map-find > div:first-child {
  min-height: 46px;
}
</style>
