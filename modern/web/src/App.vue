<script setup lang="ts">
import { useRouter } from 'vue-router'
import ErrorMessage from './components/ErrorMessage.vue'
import { useSubmit } from './composables/useSubmit'
import { useAuthStore } from './stores/auth'
import { useNoticeStore } from './stores/notice'

const auth = useAuthStore()
const notice = useNoticeStore()
const router = useRouter()
const { submitting, error, submit } = useSubmit()

function logout() {
  return submit(async () => {
    await auth.logout()
    await router.push({ name: 'login' })
  })
}

function retry() {
  window.location.reload()
}
</script>

<template>
  <header v-if="auth.user" class="topbar">
    <div class="topbar-inner">
      <RouterLink to="/products" class="brand">Stock Orders</RouterLink>
      <nav aria-label="Main">
        <RouterLink to="/products">Products</RouterLink>
        <RouterLink to="/orders">Orders</RouterLink>
      </nav>
      <div class="account">
        <span class="account-name">{{ auth.user.displayName }}</span>
        <button type="button" class="button button-quiet" :disabled="submitting" @click="logout">Log out</button>
      </div>
    </div>
  </header>
  <main>
    <p class="notice" role="status" :hidden="!notice.message">{{ notice.message }}</p>
    <ErrorMessage v-if="error" :message="error.message" />
    <ErrorMessage v-if="auth.loadError" :message="auth.loadError" @retry="retry" />
    <RouterView v-else />
  </main>
</template>
