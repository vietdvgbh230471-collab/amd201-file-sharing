import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  return {
    plugins: [react()],
    server: {
      proxy: {
        // Backend routes start with /files (see FilesController). SPA routes use /f/:code, so no clash.
        '/files': env.VITE_PROXY_TARGET || 'http://localhost:5086',
      },
    },
  }
})
