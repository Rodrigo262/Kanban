import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// In development the backends are reached through this proxy, so the browser only
// talks to one origin (the same setup Nginx provides in docker compose).
const boardsUrl = process.env.API_URL ?? 'http://localhost:5001'
const activityUrl = process.env.ACTIVITY_URL ?? 'http://localhost:5002'
const hubUrl = process.env.HUB_URL ?? 'http://localhost:5003'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    // 5173 is taken by the web container of docker compose.
    port: 5174,
    // More specific paths first: Vite uses the first prefix that matches.
    proxy: {
      '/api/activity': activityUrl,
      '/api': boardsUrl,
      '/hubs': { target: hubUrl, ws: true },
    },
  },
})
