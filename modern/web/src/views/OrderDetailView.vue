<script setup lang="ts">
import { useTemplateRef, watch } from 'vue'
import { api } from '../api'
import ErrorMessage from '../components/ErrorMessage.vue'
import LoadingMessage from '../components/LoadingMessage.vue'
import OrderStatusBadge from '../components/OrderStatusBadge.vue'
import { useLoad } from '../composables/useLoad'
import { useSubmit } from '../composables/useSubmit'
import { formatDate, formatMoney } from '../format'
import { useNoticeStore } from '../stores/notice'

const props = defineProps<{ id: number }>()

const notice = useNoticeStore()
const dialog = useTemplateRef<HTMLDialogElement>('dialog')
const { data: order, error, reload } = useLoad((signal) => api.getOrder(props.id, signal))
const { submitting, error: cancelError, submit } = useSubmit()
watch(() => props.id, reload, { immediate: true })

function cancel() {
  dialog.value?.close()
  return submit(async () => {
    order.value = await api.cancelOrder(props.id)
    notice.show('Order cancelled and stock returned.')
  })
}
</script>

<template>
  <ErrorMessage v-if="error" :message="error.status === 404 ? 'This order does not exist.' : error.message" @retry="reload" />
  <LoadingMessage v-else-if="!order" />
  <template v-else>
    <div class="page-head">
      <h1>Order #{{ order.id }} <OrderStatusBadge :status="order.status" /></h1>
      <button v-if="order.status === 'Active'" type="button" class="button button-danger" :disabled="submitting" @click="dialog?.showModal()">
        {{ submitting ? 'Cancelling…' : 'Cancel order' }}
      </button>
    </div>
    <ErrorMessage v-if="cancelError" :message="cancelError.message" @retry="reload(), (cancelError = null)" />
    <dl class="facts">
      <div>
        <dt>Customer</dt>
        <dd>{{ order.customerName }}</dd>
      </div>
      <div>
        <dt>Created</dt>
        <dd>{{ formatDate(order.createdAt) }} by {{ order.createdBy }}</dd>
      </div>
      <div v-if="order.cancelledAt">
        <dt>Cancelled</dt>
        <dd>{{ formatDate(order.cancelledAt) }} by {{ order.cancelledBy }}</dd>
      </div>
    </dl>
    <table class="list">
      <thead>
        <tr>
          <th>SKU</th>
          <th>Product</th>
          <th class="number">Quantity</th>
          <th class="number">Unit price</th>
          <th class="number">Total</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="item in order.items" :key="item.productId">
          <td data-label="SKU" class="code">{{ item.sku }}</td>
          <td data-label="Product" class="primary">{{ item.productName }}</td>
          <td data-label="Quantity" class="number">{{ item.quantity }}</td>
          <td data-label="Unit price" class="number">{{ formatMoney(item.unitPrice) }}</td>
          <td data-label="Total" class="number">{{ formatMoney(item.quantity * item.unitPrice) }}</td>
        </tr>
      </tbody>
    </table>
    <p class="total">Order total <strong>{{ formatMoney(order.totalAmount) }}</strong></p>
    <RouterLink class="button" :to="{ name: 'orders' }">Back to orders</RouterLink>

    <dialog ref="dialog" aria-labelledby="cancel-title">
      <h2 id="cancel-title">Cancel order #{{ order.id }}?</h2>
      <p>Its items go back to stock. This cannot be undone.</p>
      <div class="actions">
        <button type="button" class="button" autofocus @click="dialog?.close()">Keep order</button>
        <button type="button" class="button button-danger" @click="cancel">Cancel order</button>
      </div>
    </dialog>
  </template>
</template>
