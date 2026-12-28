<script setup lang="ts">
import { useRoute } from 'vue-router'
import { formatNumber } from '../format'
import type { PagedResult } from '../types'

defineProps<{ result: PagedResult<unknown> }>()

const route = useRoute()
const pageLink = (page: number) => ({ query: { ...route.query, page: page === 1 ? undefined : page } })
</script>

<template>
  <nav class="pager" aria-label="Pages">
    <span>{{ formatNumber(result.totalCount) }} records, page {{ formatNumber(result.page) }} of {{ formatNumber(result.totalPages) }}</span>
    <span class="pager-links">
      <RouterLink v-if="result.page > 1" class="button" :to="pageLink(result.page - 1)" rel="prev">Previous</RouterLink>
      <RouterLink v-if="result.page < result.totalPages" class="button" :to="pageLink(result.page + 1)" rel="next">Next</RouterLink>
    </span>
  </nav>
</template>
