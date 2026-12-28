<script setup lang="ts">
import { reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { api, type ProductInput } from '../api'
import ErrorMessage from '../components/ErrorMessage.vue'
import FormField from '../components/FormField.vue'
import LoadingMessage from '../components/LoadingMessage.vue'
import { useLoad } from '../composables/useLoad'
import { useSubmit } from '../composables/useSubmit'
import { useNoticeStore } from '../stores/notice'

const props = defineProps<{ id?: number }>()

const router = useRouter()
const notice = useNoticeStore()
const { submitting, error, submit } = useSubmit()
const form = reactive<ProductInput>({ sku: '', name: '', category: '', unitPrice: '', stockQuantity: '' })
const rowVersion = ref('')

const { data: loaded, error: loadError, reload } = useLoad(async (signal) => {
  if (props.id === undefined) return true
  const { sku, name, category, unitPrice, stockQuantity, rowVersion: version } = await api.getProduct(props.id, signal)
  Object.assign(form, { sku, name, category, unitPrice, stockQuantity })
  rowVersion.value = version
  return true
})
watch(() => props.id, reload, { immediate: true })

function reloadProduct() {
  error.value = null
  return reload()
}

function save() {
  return submit(async () => {
    if (props.id === undefined) await api.createProduct(form)
    else await api.updateProduct(props.id, form, rowVersion.value)
    notice.show(props.id === undefined ? 'Product added.' : 'Product saved.')
    // Going back keeps the search and page of the list the user came from.
    if (window.history.state?.back) router.back()
    else await router.push({ name: 'products' })
  })
}
</script>

<template>
  <h1>{{ id === undefined ? 'Add product' : 'Edit product' }}</h1>
  <ErrorMessage v-if="loadError" :message="loadError.status === 404 ? 'This product does not exist.' : loadError.message" @retry="reload" />
  <LoadingMessage v-else-if="!loaded" />
  <form v-else class="panel form" @submit.prevent="save">
    <div v-if="error" class="error" role="alert">
      <p>{{ error.message }}</p>
      <button v-if="error.status === 409 && id !== undefined" type="button" class="button" @click="reloadProduct">Reload product</button>
    </div>
    <FormField v-slot="field" label="SKU" :error="error?.fieldErrors.sku">
      <input v-bind="field" v-model="form.sku" maxlength="30" autocomplete="off" required />
    </FormField>
    <FormField v-slot="field" label="Name" :error="error?.fieldErrors.name">
      <input v-bind="field" v-model="form.name" maxlength="150" autocomplete="off" required />
    </FormField>
    <FormField v-slot="field" label="Category" :error="error?.fieldErrors.category">
      <input v-bind="field" v-model="form.category" maxlength="50" autocomplete="off" required />
    </FormField>
    <div class="field-row">
      <FormField v-slot="field" label="Unit price" :error="error?.fieldErrors.unitPrice">
        <input v-bind="field" v-model="form.unitPrice" type="number" min="0" max="999999.99" step="0.01" required />
      </FormField>
      <FormField v-slot="field" label="Stock quantity" :error="error?.fieldErrors.stockQuantity">
        <input v-bind="field" v-model="form.stockQuantity" type="number" min="0" max="1000000" step="1" required />
      </FormField>
    </div>
    <div class="actions">
      <button type="submit" class="button button-primary" :disabled="submitting">{{ submitting ? 'Saving…' : 'Save' }}</button>
      <RouterLink :to="{ name: 'products' }" class="button">Cancel</RouterLink>
    </div>
  </form>
</template>
