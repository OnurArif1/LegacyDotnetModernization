<script setup lang="ts">
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import ErrorMessage from '../components/ErrorMessage.vue'
import FormField from '../components/FormField.vue'
import { useSubmit } from '../composables/useSubmit'
import { useAuthStore } from '../stores/auth'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const { submitting, error, submit } = useSubmit()
const userName = ref('')
const password = ref('')

function login() {
  return submit(async () => {
    await auth.login(userName.value, password.value)
    const redirect = route.query.redirect
    await router.replace(typeof redirect === 'string' && redirect.startsWith('/') ? redirect : '/products')
  })
}
</script>

<template>
  <section class="login panel">
    <h1>Log in to Stock Orders</h1>
    <ErrorMessage v-if="error" :message="error.message" />
    <form @submit.prevent="login">
      <FormField v-slot="field" label="User name">
        <input v-bind="field" v-model="userName" autocomplete="username" autocapitalize="none" maxlength="50" required />
      </FormField>
      <FormField v-slot="field" label="Password">
        <input v-bind="field" v-model="password" type="password" autocomplete="current-password" maxlength="128" required />
      </FormField>
      <button type="submit" class="button button-primary" :disabled="submitting">
        {{ submitting ? 'Logging in…' : 'Log in' }}
      </button>
    </form>
  </section>
</template>
