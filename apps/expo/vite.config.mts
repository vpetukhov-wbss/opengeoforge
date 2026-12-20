import { defineConfig } from 'vite';

// Only preview the exported web app against the loopback Gateway.
export default defineConfig({
  preview: { proxy: { '/api/v1/': 'http://127.0.0.1:5080' } },
});
