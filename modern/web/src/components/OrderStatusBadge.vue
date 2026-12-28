<script setup lang="ts">
import type { OrderStatus } from '../types'

defineProps<{ status: OrderStatus }>()
</script>

<template>
  <span class="badge" :class="{ 'badge-active': status === 'Active' }">{{ status }}</span>
</template>
