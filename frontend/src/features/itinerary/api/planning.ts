import { http, attempt } from '@/shared/api/http'
import { computed, ref, watch, onMounted, onUnmounted, type Ref } from 'vue'
import { useRoute } from 'vue-router'
import { roundTrip, loadDays, type Stop, type Day } from './days'
export type Proposal = {
  id: string
  version: string
  place: Stop['place']
  note: string
  author: string
  authorAlias?: string
  mine: boolean
  votes: number
  original: boolean
  contributors: string[]
}
export type Slot = {
  id: string
  revision: string
  start: string
  end: string
  options: Proposal[]
  preview: string
  finalId: string | null
  tied: boolean
  canEdit: boolean
  pendingVote: string | null
  myVote: string | null
  voteVersion: string
  myChoice: string | null
  choiceVersion: string
  skip: boolean
}
export type Plan = {
  date: string
  hotel?: Day['hotel']
  version: string
  me: string | null
  slots: Slot[]
  routes: {
    key: string
    label: string
    stops: { slotId: string; candidateId: string; source: string }[]
  }[]
}
export type Command = {
  action: string
  slotId: string
  candidateId?: string | null
  version?: string
  skip?: boolean
  note?: string
  start?: string
  end?: string
  confirm?: boolean
}
export function usePlanning(current: Ref<Day | undefined>, days: Ref<Day[]>, saving: Ref<boolean>) {
  const route = useRoute(),
    plan = ref<Plan>(),
    mode = ref(String(route.query.route || 'preview')),
    compare = ref(String(route.query.compare || '')),
    focus = ref<{ slot: string; id: string }>()
  let seq = 0,
    timer: number
  async function apply(data: Plan, n: number) {
    if (n !== seq || data.date !== current.value?.localDate) return
    if (
      data.version !== current.value.version ||
      data.hotel?.version !== current.value.hotel?.version
    ) {
      const result = await loadDays()
      if (n !== seq) return
      days.value = result.days
    }
    plan.value = data
    if (!data.routes.some((r) => r.key === mode.value)) mode.value = 'preview'
    if (!data.routes.some((r) => r.key === compare.value)) compare.value = ''
  }
  async function refresh() {
    if (document.hidden || saving.value || !current.value) return
    const n = ++seq
    await attempt(async () => {
      const { data } = await http.get<Plan>('planning/' + current.value!.localDate)
      await apply(data, n)
    })
  }
  async function change(cmd: Command) {
    if (saving.value || !current.value) return
    saving.value = true
    const n = ++seq
    try {
      await attempt(async () => {
        const { data } = await http.post<Plan>('planning/' + current.value!.localDate, cmd)
        focus.value = undefined
        await apply(data, n)
      })
    } finally {
      saving.value = false
      if (current.value?.localDate !== plan.value?.date) void refresh()
    }
  }
  watch(
    () => current.value?.localDate,
    () => {
      plan.value = undefined
      focus.value = undefined
      void refresh()
    },
    { immediate: true },
  )
  watch([mode, compare], () => {
    focus.value = undefined
    if (mode.value === compare.value) compare.value = ''
  })
  onMounted(() => {
    timer = window.setInterval(() => {
      if (!document.querySelector('dialog[open],input:focus,select:focus')) void refresh()
    }, 8000)
    document.addEventListener('visibilitychange', refresh)
  })
  onUnmounted(() => {
    seq++
    clearInterval(timer)
    document.removeEventListener('visibilitychange', refresh)
  })
  const slots = computed(() => new Map(plan.value?.slots.map((s) => [s.id, s])))
  function path(key: string, preview = false): Stop[] {
    const r = plan.value?.routes.find((r) => r.key === key)
    if (!r) return preview ? current.value?.items || [] : []
    return plan.value!.slots.flatMap((s) => {
      const id =
        (preview && focus.value?.slot === s.id ? focus.value.id : undefined) ??
        r.stops.find((x) => x.slotId === s.id)?.candidateId
      const option = s.options.find((o) => o.id === id)
      return option
        ? [
            {
              slotId: s.id,
              startTime: s.start,
              endTime: s.end,
              note: option.note,
              place: option.place,
            },
          ]
        : []
    })
  }
  const primary = computed(() => roundTrip(path(mode.value, true), current.value?.hotel)),
    secondary = computed(() =>
      compare.value ? roundTrip(path(compare.value), current.value?.hotel) : [],
    )
  const mapKey = computed(() =>
    JSON.stringify([
      current.value?.localDate,
      current.value?.hotel?.id,
      ...[primary.value, secondary.value].map((list) =>
        list.map((s) => [
          s.hotelLeg,
          s.slotId,
          s.place.id,
          s.place.data.latitude,
          s.place.data.longitude,
        ]),
      ),
    ]),
  )
  return { plan, slots, change, refresh, mode, compare, primary, secondary, focus, mapKey }
}
