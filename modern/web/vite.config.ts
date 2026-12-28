import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [vue()],
  server: {
    // Same origin as in production, so cookies work without CORS.
    proxy: { '/api': 'http://localhost:5080' },
  },
})
