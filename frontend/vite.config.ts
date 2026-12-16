import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import tailwind from '@tailwindcss/vite'
import { fileURLToPath } from 'node:url'
import { readFileSync } from 'node:fs'
const proxy = { target: 'https://localhost:7443', secure: false }
export default defineConfig({
  plugins: [vue(), tailwind()],
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  server: {
    host: 'localhost',
    https: process.env.DEV_CERT
      ? { pfx: readFileSync(process.env.DEV_CERT), passphrase: process.env.DEV_PASSWORD }
      : undefined,
    proxy: { '/api': proxy, '/connect': proxy, '/mcp': proxy, '/.well-known': proxy },
  },
})
