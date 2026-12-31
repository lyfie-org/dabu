import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';

const apiTarget = process.env.DABU_API ?? 'http://localhost:5310';

export default defineConfig({
  plugins: [react()],
  build: {
    outDir: '../dabu.api/src/Dabu.Api/wwwroot',
    emptyOutDir: true,
    assetsInlineLimit: 0,
  },
  server: {
    proxy: {
      '/api': apiTarget,
      '/health': apiTarget,
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: './src/test-setup.ts',
  },
});
