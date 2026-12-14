import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// In development the gateway is reached through this proxy, so the browser only talks to
// one origin (the same setup Nginx provides in docker compose). Not 5000: macOS uses it for AirPlay.
const gatewayUrl = process.env.GATEWAY_URL ?? 'http://localhost:5100'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    // 5173 is taken by the web container of docker compose.
    port: 5174,
    proxy: {
      '/api': gatewayUrl,
      '/hubs': { target: gatewayUrl, ws: true },
    },
  },
})
