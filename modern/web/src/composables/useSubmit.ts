import { ref, shallowRef } from 'vue'
import { ApiError } from '../api'

/** Runs a form action once at a time and keeps its error for display. */
export function useSubmit() {
  const submitting = ref(false)
  const error = shallowRef<ApiError | null>(null)

  async function submit(action: () => Promise<unknown>) {
    if (submitting.value) return
    submitting.value = true
    error.value = null
    try {
      await action()
    } catch (reason) {
      if (!(reason instanceof ApiError)) throw reason
      error.value = reason
    } finally {
      submitting.value = false
    }
  }

  return { submitting, error, submit }
}
