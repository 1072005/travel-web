import { ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { attempt } from '@/shared/api/http'
import { list, get } from '../api/placeApi'
import type { Place } from '../schemas/placeSchema'
export function usePlaces() {
  const route = useRoute()
  const items = ref<Place[]>([]),
    selected = ref<Place>(),
    loading = ref(false)
  let sequence = 0
  watch(
    () => route.fullPath,
    async () => {
      const current = ++sequence
      loading.value = true
      await attempt(async () => {
        const data = await list(route.query)
        const id = String(route.params.id || '')
        const active = id ? (data.find((p) => p.id === id) ?? (await get(id))) : data[0]
        if (current === sequence) {
          items.value = data
          selected.value = active
        }
      })
      if (current === sequence) loading.value = false
    },
    { immediate: true },
  )
  return { items, selected, loading }
}
