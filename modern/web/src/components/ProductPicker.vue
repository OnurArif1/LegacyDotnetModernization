<script setup lang="ts">
import { onScopeDispose, ref, watch } from 'vue'
import { api } from '../api'
import { useLoad } from '../composables/useLoad'
import { formatMoney, formatNumber } from '../format'
import type { ProductListItem } from '../types'

const emit = defineEmits<{ pick: [product: ProductListItem] }>()

const term = ref('')
const { data, error, loading, reload } = useLoad((signal) => api.getProducts(term.value.trim(), 1, signal, 8))
let timer: ReturnType<typeof setTimeout> | undefined

watch(term, () => {
  clearTimeout(timer)
  data.value = null
  error.value = null
  if (isSearching()) timer = setTimeout(reload, 250)
})
onScopeDispose(() => clearTimeout(timer))

function isSearching() {
  return term.value.trim().length >= 2
}

function pick(product: ProductListItem) {
  term.value = ''
  emit('pick', product)
}
</script>

<template>
  <div class="field picker">
    <label for="product-search">Add product</label>
    <input
      id="product-search"
      v-model="term"
      type="search"
      placeholder="Type a name or SKU"
      autocomplete="off"
      maxlength="150"
      @keydown.enter.prevent
    />
    <div v-if="isSearching()" class="picker-results">
      <p v-if="error" class="picker-message field-error" role="alert">{{ error.message }}</p>
      <p v-else-if="loading || !data" class="picker-message" role="status">Searching…</p>
      <p v-else-if="data.items.length === 0" class="picker-message" role="status">No products found.</p>
      <ul v-else>
        <li v-for="product in data.items" :key="product.id">
          <button type="button" :disabled="product.stockQuantity === 0" @click="pick(product)">
            <span>{{ product.name }}</span>
            <small>
              {{ product.sku }} · {{ formatMoney(product.unitPrice) }} ·
              {{ product.stockQuantity === 0 ? 'out of stock' : `${formatNumber(product.stockQuantity)} in stock` }}
            </small>
          </button>
        </li>
      </ul>
    </div>
  </div>
</template>
