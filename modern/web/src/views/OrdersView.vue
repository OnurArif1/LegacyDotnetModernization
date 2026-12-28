<script setup lang="ts">
import { computed, watch } from 'vue'
import { useRoute } from 'vue-router'
import { api } from '../api'
import ErrorMessage from '../components/ErrorMessage.vue'
import ListPager from '../components/ListPager.vue'
import LoadingMessage from '../components/LoadingMessage.vue'
import OrderStatusBadge from '../components/OrderStatusBadge.vue'
import { useLoad } from '../composables/useLoad'
import { formatDate, formatMoney } from '../format'

const route = useRoute()
const page = computed(() => Math.max(1, Math.trunc(Number(route.query.page)) || 1))
const { data, error, loading, reload } = useLoad((signal) => api.getOrders(page.value, signal))
watch(page, reload, { immediate: true })
</script>

<template>
  <div class="page-head">
    <h1>Orders</h1>
    <RouterLink class="button button-primary" :to="{ name: 'order-new' }">New order</RouterLink>
  </div>

  <ErrorMessage v-if="error" :message="error.message" @retry="reload" />
  <LoadingMessage v-else-if="!data" />
  <div v-else-if="data.items.length === 0" class="state">
    <p>There are no orders yet.</p>
  </div>
  <div v-else :class="{ stale: loading }" :aria-busy="loading">
    <table class="list">
      <thead>
        <tr>
          <th>Order</th>
          <th>Customer</th>
          <th>Created</th>
          <th>Created by</th>
          <th class="number">Lines</th>
          <th class="number">Total</th>
          <th>Status</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="order in data.items" :key="order.id">
          <td data-label="Order"><RouterLink :to="{ name: 'order', params: { id: order.id } }">#{{ order.id }}</RouterLink></td>
          <td data-label="Customer" class="primary">{{ order.customerName }}</td>
          <td data-label="Created">{{ formatDate(order.createdAt) }}</td>
          <td data-label="Created by">{{ order.createdBy }}</td>
          <td data-label="Lines" class="number">{{ order.itemCount }}</td>
          <td data-label="Total" class="number">{{ formatMoney(order.totalAmount) }}</td>
          <td data-label="Status"><OrderStatusBadge :status="order.status" /></td>
        </tr>
      </tbody>
    </table>
    <ListPager :result="data" />
  </div>
</template>
