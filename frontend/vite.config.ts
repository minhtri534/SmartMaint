import { fileURLToPath, URL } from 'node:url'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
  },
  server: {
    port: 5173,
    strictPort: true,
    // Local dev: the browser calls /api on the Vite origin and Vite forwards it to the .NET API,
    // so no CORS setup is needed. In production VITE_API_BASE_URL points at Railway instead.
    proxy: {
      // ws: true also forwards the realtime WebSocket (/api/realtime).
      '/api': { target: 'http://localhost:5080', ws: true },
      '/health': 'http://localhost:5080',
    },
  },
})
