import { defineConfig } from '@playwright/test'
export default defineConfig({
  use: { channel: 'msedge', baseURL: 'http://127.0.0.1:5197', viewport: { width: 1440, height: 900 } },
  webServer: {
    command: 'node node_modules/vite/bin/vite.js preview --port 5197 --host 127.0.0.1 --strictPort',
    url: 'http://127.0.0.1:5197',
    reuseExistingServer: false,
  },
  workers: 1,
})
