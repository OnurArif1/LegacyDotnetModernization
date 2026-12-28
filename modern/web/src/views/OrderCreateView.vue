<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { useRouter } from 'vue-router'
import { api } from '../api'
import ErrorMessage from '../components/ErrorMessage.vue'
import FormField from '../components/FormField.vue'
import ProductPicker from '../components/ProductPicker.vue'
import { useSubmit } from '../composables/useSubmit'
import { formatMoney, formatNumber } from '../format'
import { useNoticeStore } from '../stores/notice'
import type { ProductListItem } from '../types'

const router = useRouter()
const notice = useNoticeStore()
const { submitting, error, submit } = useSubmit()
const customerName = ref('')
const lines = ref<{ product: ProductListItem; quantity: number | '' }[]>([])
const total = computed(() => lines.value.reduce((sum, line) => sum + Number(line.quantity) * line.product.unitPrice, 0))

const quantityId = (productId: number) => `quantity-${productId}`

async function addProduct(product: ProductListItem) {
  if (!lines.value.some((line) => line.product.id === product.id)) {
    lines.value.push({ product, quantity: 1 })
    await nextTick()
  }
  const input = document.getElementById(quantityId(product.id)) as HTMLInputElement
  input.focus()
  input.select()
}

function removeLine(productId: number) {
  lines.value = lines.value.filter((line) => line.product.id !== productId)
}

function create() {
  return submit(async () => {
    const order = await api.createOrder(
      customerName.value,
      lines.value.map((line) => ({ productId: line.product.id, quantity: line.quantity })),
    )
    notice.show('Order created.')
    await router.replace({ name: 'order', params: { id: order.id } })
  })
}
</script>

<template>
  <h1>New order</h1>
  <form class="panel form form-wide" @submit.prevent="create">
    <ErrorMessage v-if="error" :message="error.message" />
    <FormField v-slot="field" label="Customer name" :error="error?.fieldErrors.customerName">
      <input v-bind="field" v-model="customerName" maxlength="150" autocomplete="off" required />
    </FormField>
    <ProductPicker @pick="addProduct" />

    <p v-if="lines.length === 0" class="state state-small">No products added yet. Search above to add the first one.</p>
    <template v-else>
      <ul class="lines">
        <li v-for="line in lines" :key="line.product.id">
          <div class="line-product">
            <span>{{ line.product.name }}</span>
            <small>
              {{ line.product.sku }} · {{ formatMoney(line.product.unitPrice) }} · {{ formatNumber(line.product.stockQuantity) }} in stock
            </small>
            <small v-if="Number(line.quantity) > line.product.stockQuantity" class="field-error" role="status">
              More than the available stock.
            </small>
          </div>
          <input
            :id="quantityId(line.product.id)"
            v-model="line.quantity"
            type="number"
            min="1"
            max="10000"
            step="1"
            required
            :aria-label="`Quantity of ${line.product.name}`"
          />
          <span class="line-total">{{ formatMoney(Number(line.quantity) * line.product.unitPrice) }}</span>
          <button type="button" class="button button-quiet" :aria-label="`Remove ${line.product.name}`" @click="removeLine(line.product.id)">
            Remove
          </button>
        </li>
      </ul>
      <p class="total">Order total <strong>{{ formatMoney(total) }}</strong></p>
    </template>

    <div class="actions">
      <button type="submit" class="button button-primary" :disabled="submitting || lines.length === 0">
        {{ submitting ? 'Creating…' : 'Create order' }}
      </button>
      <RouterLink :to="{ name: 'orders' }" class="button">Cancel</RouterLink>
    </div>
  </form>
</template>
