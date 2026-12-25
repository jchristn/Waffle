import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// The browser talks to one origin. In development and preview, Vite proxies the API paths to the Waffle server
// (or to the mock API, which only the tests and `npm run dev:mock` start). In production nginx does the same.
const target = process.env.WAFFLE_API_URL ?? 'http://127.0.0.1:8840';
// The host the browser asked for is passed on (`changeOrigin: false`), because the event socket compares it with `Origin`.
const proxy = {
  // Exact, because the pages /api-explorer and /mcp-explorer start with the same letters.
  '^/api/': { target, changeOrigin: false, ws: true },
  '^/mcp$': { target, changeOrigin: false },
  '/openapi.json': { target, changeOrigin: false },
  '/health': { target, changeOrigin: false },
  '/ready': { target, changeOrigin: false },
};

export default defineConfig({
  plugins: [react()],
  server: { host: '127.0.0.1', port: 8841, proxy },
  preview: { host: '127.0.0.1', port: 8841, proxy },
  build: {
    outDir: 'dist',
    sourcemap: false,
    rollupOptions: {
      output: {
        manualChunks(id: string): string | undefined {
          if (/node_modules\/(react|react-dom|react-router|react-router-dom|scheduler)\//.test(id)) return 'vendor';
          if (/node_modules\/(i18next|react-i18next)\//.test(id)) return 'i18n';
          return undefined;
        },
      },
    },
  },
});
