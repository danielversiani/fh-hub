import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vite';

/**
 * Builds the 3D telemetry page of the Windows app (ADR-0025) into one script that the app embeds
 * in its .exe (`pnpm app:viewer`; the app's build runs it). The output is build output, never
 * edited by hand.
 */
export default defineConfig({
  logLevel: 'warn',
  // The site's public/ folder is not part of the app.
  publicDir: false,
  build: {
    lib: {
      entry: fileURLToPath(new URL('./app-main.ts', import.meta.url)),
      formats: ['iife'],
      name: 'ForzaPaddockTelemetry3D',
      fileName: () => 'viewer.js',
    },
    outDir: fileURLToPath(new URL('../../app/src/ForzaPaddock.App/obj/viewer', import.meta.url)),
    emptyOutDir: true,
    target: 'es2020',
    minify: true,
  },
});
