<script setup lang="ts">
import { computed } from 'vue'
import type { Member } from '../api/companions'
const props = defineProps<{ member: Member }>()
const label = computed(() => props.member.displayName || '旅伴')
const initials = computed(() => Array.from(label.value).slice(0, 2).join(''))
</script>
<template>
  <img
    v-if="member.photo"
    class="portrait"
    :src="'/api/v1/companions/avatar/' + member.alias"
    :alt="label"
    :title="label"
  />
  <span v-else class="portrait" :aria-label="label" :title="label">{{ initials }}</span>
</template>
<style scoped>
.portrait {
  width: 38px;
  height: 38px;
  border-radius: 50%;
  background: #edf0f5;
  display: inline-grid;
  place-items: center;
  font-size: 14px;
  font-weight: 600;
  object-fit: cover;
  flex: none;
}
</style>
