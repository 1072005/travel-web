<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import { MapPin, Globe, Navigation, Pencil, Trash2, Clock } from '@lucide/vue'
import { useRouter } from 'vue-router'
import { useAuth } from '@/features/auth/stores/authStore'
import { attempt } from '@/shared/api/http'
import { statuses, type Place } from '../schemas/placeSchema'
import { image, remove } from '../api/placeApi'
const props = defineProps<{ place: Place }>()
const emit = defineEmits<{ deleted: [] }>()
const auth = useAuth(),
  router = useRouter()
const d = computed(() => props.place.data)
const current = ref(props.place.images.find((i) => i.isCover))
watch(
  () => props.place,
  () => (current.value = props.place.images.find((i) => i.isCover)),
)
const maps = computed(
  () =>
    d.value.mapUrl ||
    'https://www.google.com/maps/search/?api=1&query=' +
      encodeURIComponent(
        d.value.latitude != null && d.value.longitude != null
          ? d.value.latitude + ',' + d.value.longitude
          : d.value.address || d.value.name,
      ),
)
function erase() {
  if (confirm('確定刪除「' + d.value.name + '」？'))
    attempt(async () => {
      await remove(props.place)
      await router.push('/places')
      emit('deleted')
    })
}
</script>
<template>
  <article class="detail">
    <img
      v-if="current"
      class="hero"
      :src="image(place, current)"
      :alt="current.altText || d.name"
    />
    <div v-if="place.images.length > 1" class="flex flex-wrap gap-2 mt-3">
      <button v-for="i in place.images" :key="i.id" class="p-0" @click="current = i">
        <img
          class="w-16 h-12 object-cover rounded"
          :src="image(place, i)"
          :alt="i.altText || '相片 ' + (i.sortOrder + 1)"
        />
      </button>
    </div>
    <div class="flex gap-2 items-center mt-5 text-blue-700 font-semibold">
      {{ d.category }} · {{ statuses[d.status] }}
      <div class="grow"></div>
      <template v-if="auth.user"
        ><RouterLink class="btn" :to="'/places/' + place.id + '/edit'"><Pencil />編輯</RouterLink
        ><button aria-label="刪除景點" @click="erase"><Trash2 /></button
      ></template>
    </div>
    <h1>{{ d.name }}</h1>
    <p v-if="d.address" class="flex items-center gap-2"><MapPin />{{ d.address }}</p>
    <p class="whitespace-pre-wrap my-4">{{ d.description }}</p>
    <div class="flex flex-wrap gap-2 pb-6">
      <a class="primary" :href="maps" target="_blank" rel="noopener noreferrer"
        ><Navigation />開啟地圖</a
      ><a
        v-if="d.websiteUrl"
        class="btn border"
        :href="d.websiteUrl"
        target="_blank"
        rel="noopener noreferrer"
        ><Globe />官方網站</a
      >
    </div>
    <dl class="border-y py-4 grid grid-cols-[auto_1fr] gap-4">
      <template v-if="d.durationMinutes"
        ><dt>停留時間</dt>
        <dd>{{ d.durationMinutes }} 分鐘</dd></template
      >
      <template v-if="d.estimatedCost != null"
        ><dt>預估費用</dt>
        <dd>{{ d.currency }} {{ d.estimatedCost.toLocaleString() }}</dd></template
      >
      <template v-if="d.openingHoursNote"
        ><dt>營業資訊</dt>
        <dd>{{ d.openingHoursNote }}</dd></template
      >
      <dt class="flex gap-1 items-center"><Clock />更新時間</dt>
      <dd>{{ new Date(place.updatedAt).toLocaleString('zh-TW') }}</dd>
    </dl>
  </article>
</template>
