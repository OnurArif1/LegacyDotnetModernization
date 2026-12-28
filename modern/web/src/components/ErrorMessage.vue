<script setup lang="ts">
// Declared as a prop so that the button only appears where the parent passes @retry.
defineProps<{ message: string; onRetry?: () => void }>()
</script>

<template>
  <div class="error" role="alert">
    <p>{{ message }}</p>
    <button v-if="onRetry" type="button" class="button" @click="onRetry">Try again</button>
  </div>
</template>
