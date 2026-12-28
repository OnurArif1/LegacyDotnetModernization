import { createPinia } from 'pinia'
import { createApp } from 'vue'
import { setSessionExpiredHandler } from './api'
import App from './App.vue'
import { router } from './router'
import { useAuthStore } from './stores/auth'
import './style.css'

const app = createApp(App).use(createPinia()).use(router)

setSessionExpiredHandler(() => {
  useAuthStore().clear()
  void router.push({ name: 'login', query: { redirect: router.currentRoute.value.fullPath } })
})

app.mount('#app')
