<script setup lang="ts">
import { ref } from 'vue'
import { attempt, message } from '@/shared/api/http'
import { album, image } from '../api/placeApi'
import type { Place, ImageItem } from '../schemas/placeSchema'
const p = defineModel<Place>({ required: true })
const busy = ref(false)
async function change(body: FormData | Partial<ImageItem> | null, item?: ImageItem) {
  if (!body && !confirm('確定移除圖片？')) return
  busy.value = true
  try {
    await attempt(async () => {
      p.value = await album(p.value, body, item)
      message.value = '相簿已更新'
    })
  } finally {
    busy.value = false
  }
}
function upload(e: Event) {
  const input = e.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  input.value = ''
  if (file.size > 10485760) {
    message.value = '圖片上限 10 MB'
    return
  }
  const form = new FormData()
  form.set('file', file)
  change(form)
}
</script>
<template>
  <fieldset :disabled="busy" class="border-t pt-5">
    <h2>相簿 · {{ p.images.length }} / 10</h2>
    <label
      >上傳圖片（JPEG、PNG、WebP，最多 10 MB）<input
        type="file"
        accept="image/png,image/jpeg,image/webp"
        :disabled="p.images.length >= 10"
        @change="upload"
    /></label>
    <div v-for="i in p.images" :key="i.id" class="flex items-center gap-2 flex-wrap border-b py-3">
      <img class="rounded w-24 h-16 object-cover" :src="image(p, i)" :alt="i.altText" />
      <input
        class="max-w-60"
        aria-label="圖片替代文字"
        placeholder="圖片替代文字"
        maxlength="250"
        :value="i.altText"
        @change="change({ altText: ($event.target as HTMLInputElement).value }, i)"
      />
      <button :disabled="i.isCover" @click="change({ isCover: true }, i)">
        {{ i.isCover ? '封面' : '設為封面' }}
      </button>
      <button :disabled="!i.sortOrder" @click="change({ sortOrder: i.sortOrder - 1 }, i)">
        前移
      </button>
      <button @click="change(null, i)">刪除</button>
    </div>
  </fieldset>
</template>
