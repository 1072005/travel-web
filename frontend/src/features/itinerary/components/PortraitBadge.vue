<script setup lang="ts">
import type { Member } from '../api/companions'
defineProps<{ member: Member }>()
</script>
<template>
  <img
    v-if="member.photo"
    class="portrait"
    :src="'/api/v1/companions/avatar/' + member.alias"
    alt="旅伴頭像"
  />
  <span v-else class="portrait">{{ member.alias.slice(0, 2) }}</span>
</template>
