<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { api } from '../api'
import ErrorMessage from '../components/ErrorMessage.vue'
import ListPager from '../components/ListPager.vue'
import LoadingMessage from '../components/LoadingMessage.vue'
import { useLoad } from '../composables/useLoad'
import { formatMoney, formatNumber } from '../format'
import { useAuthStore } from '../stores/auth'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

// The address holds the search and page, so results can be shared and the back button works.
const search = computed(() => (typeof route.query.search === 'string' ? route.query.search : ''))
const page = computed(() => Math.max(1, Math.trunc(Number(route.query.page)) || 1))
const searchInput = ref('')
const { data, error, loading, reload } = useLoad((signal) => api.getProducts(search.value, page.value, signal))

watch(search, (value) => (searchInput.value = value), { immediate: true })
watch([search, page], reload, { immediate: true })

function applySearch() {
  return router.push({ query: { search: searchInput.value.trim() || undefined } })
}
</script>

<template>
  <div class="page-head">
    <h1>Products</h1>
    <RouterLink v-if="auth.isAdmin" class="button button-primary" :to="{ name: 'product-new' }">Add product</RouterLink>
  </div>
  <form class="search" role="search" @submit.prevent="applySearch">
    <input v-model="searchInput" type="search" aria-label="Search products" placeholder="Name or SKU" maxlength="150" />
    <button type="submit" class="button">Search</button>
  </form>

  <ErrorMessage v-if="error" :message="error.message" @retry="reload" />
  <LoadingMessage v-else-if="!data" />
  <div v-else-if="data.items.length === 0" class="state">
    <p>{{ search ? `No products match “${search}”.` : 'There are no products yet.' }}</p>
    <RouterLink v-if="search" class="button" :to="{ name: 'products' }">Show all products</RouterLink>
  </div>
  <div v-else :class="{ stale: loading }" :aria-busy="loading">
    <table class="list">
      <thead>
        <tr>
          <th>SKU</th>
          <th>Name</th>
          <th>Category</th>
          <th class="number">Unit price</th>
          <th class="number">Stock</th>
          <th v-if="auth.isAdmin"><span class="visually-hidden">Actions</span></th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="product in data.items" :key="product.id">
          <td data-label="SKU" class="code">{{ product.sku }}</td>
          <td data-label="Name" class="primary">{{ product.name }}</td>
          <td data-label="Category">{{ product.category }}</td>
          <td data-label="Unit price" class="number">{{ formatMoney(product.unitPrice) }}</td>
          <td data-label="Stock" class="number" :class="{ empty: product.stockQuantity === 0 }">
            {{ formatNumber(product.stockQuantity) }}
          </td>
          <td v-if="auth.isAdmin" class="number">
            <RouterLink :to="{ name: 'product-edit', params: { id: product.id } }" :aria-label="`Edit ${product.name}`">Edit</RouterLink>
          </td>
        </tr>
      </tbody>
    </table>
    <ListPager :result="data" />
  </div>
</template>
