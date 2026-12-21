import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

/**
 * O Tessera vem do repositório ao lado, por link local: `dedupe` garante uma única cópia de
 * React, MUI e Emotion, e `fs.allow` deixa o Vite ler os arquivos dele.
 * A API responde no mesmo endereço do site (`/api`), então o cookie de login funciona sem CORS.
 */
export default defineConfig({
  plugins: [react()],
  resolve: {
    dedupe: ['react', 'react-dom', '@mui/material', '@emotion/react', '@emotion/styled'],
  },
  server: {
    port: 5173,
    strictPort: true,
    proxy: { '/api': 'http://localhost:5144' },
    fs: { allow: ['.', '../../tessera/packages', '../../tessera/node_modules'] },
  },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.test.{ts,tsx}'],
    setupFiles: ['src/test/setup.ts'],
    // Só o que vem do repositório do Tessera passa pelo Vite, para usar a nossa cópia do React e do MUI. O resto o Node carrega direto, mais rápido.
    server: { deps: { inline: [/[\\/]tessera[\\/]/] } },
    // Guarda o Tessera já convertido entre uma execução e outra.
    fsModuleCache: true,
    testTimeout: 20_000,
  },
})
