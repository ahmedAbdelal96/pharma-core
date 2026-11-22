import react from '@vitejs/plugin-react-swc'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig } from 'vite'
import { fileURLToPath, URL } from 'node:url'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    // Keep browser requests same-origin in real Chromium runs; the target is
    // overridable so isolated E2E databases can use a temporary API process.
    proxy: {
      '/api': process.env.VITE_API_PROXY_TARGET ?? 'http://localhost:5080',
      '/health': process.env.VITE_API_PROXY_TARGET ?? 'http://localhost:5080',
    },
  },
})
