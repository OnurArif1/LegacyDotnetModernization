import { defineStore } from 'pinia'
import { ref } from 'vue'

/** One short confirmation message, such as "Product saved." */
export const useNoticeStore = defineStore('notice', () => {
  const message = ref('')
  let timer: ReturnType<typeof setTimeout> | undefined

  function show(text: string) {
    message.value = text
    clearTimeout(timer)
    timer = setTimeout(() => (message.value = ''), 5000)
  }

  return { message, show }
})
