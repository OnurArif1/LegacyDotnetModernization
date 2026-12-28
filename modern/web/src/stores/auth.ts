import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { api, ApiError } from '../api'
import type { User } from '../types'

export const useAuthStore = defineStore('auth', () => {
  const user = ref<User | null>(null)
  const loadError = ref<string | null>(null)
  const isAdmin = computed(() => user.value?.role === 'Admin')
  let loaded = false

  /** Restores the session from the cookie. Asks the server only once. */
  async function ensureLoaded() {
    if (loaded) return
    try {
      user.value = await api.getCurrentUser()
    } catch (error) {
      if (!(error instanceof ApiError)) throw error
      if (error.status !== 401) {
        loadError.value = error.message
        return
      }
    }
    loadError.value = null
    loaded = true
  }

  async function login(userName: string, password: string) {
    user.value = await api.login(userName, password)
  }

  async function logout() {
    await api.logout()
    user.value = null
  }

  function clear() {
    user.value = null
  }

  return { user, loadError, isAdmin, ensureLoaded, login, logout, clear }
})
