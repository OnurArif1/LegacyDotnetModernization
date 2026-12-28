import { onScopeDispose, ref, shallowRef } from 'vue'
import { ApiError } from '../api'

/** Tracks loading and error state. A new call aborts the previous one, so late responses cannot win. */
export function useLoad<T>(load: (signal: AbortSignal) => Promise<T>) {
  const data = shallowRef<T | null>(null)
  const error = shallowRef<ApiError | null>(null)
  const loading = ref(false)
  let controller: AbortController | null = null

  async function reload() {
    controller?.abort()
    const current = (controller = new AbortController())
    loading.value = true
    error.value = null
    try {
      const result = await load(current.signal)
      if (!current.signal.aborted) data.value = result
    } catch (reason) {
      if (current.signal.aborted) return
      if (!(reason instanceof ApiError)) throw reason
      data.value = null
      error.value = reason
    } finally {
      if (!current.signal.aborted) loading.value = false
    }
  }

  onScopeDispose(() => controller?.abort())
  return { data, error, loading, reload }
}
