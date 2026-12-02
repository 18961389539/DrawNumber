import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [vue()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: 'http://localhost:5088', changeOrigin: true },
      '/storage': { target: 'http://localhost:5088', changeOrigin: true },
    },
  },
})
