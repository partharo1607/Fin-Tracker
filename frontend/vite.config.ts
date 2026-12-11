import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Dev:   npm run dev  → http://localhost:5173, /api is proxied to the .NET API on :5080
// Build: npm run build → writes into the API's wwwroot so `dotnet run` serves the whole app
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: { '/api': 'http://localhost:5080' },
  },
  build: {
    outDir: '../backend/FinTracker.Api/wwwroot',
    emptyOutDir: true,
  },
});
