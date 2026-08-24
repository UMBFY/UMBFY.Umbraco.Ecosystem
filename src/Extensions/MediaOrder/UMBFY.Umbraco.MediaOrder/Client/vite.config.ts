import { defineConfig } from "vite";

/**
 * Emits the backoffice package into the Razor Class Library wwwroot so
 * `dotnet build` / `dotnet pack` publish static web assets under:
 * /App_Plugins/UMBFY.MediaOrder/
 */
export default defineConfig({
  publicDir: "public",
  build: {
    lib: {
      entry: "src/bundle.manifests.ts",
      formats: ["es"],
      fileName: "umbfy-media-order",
    },
    outDir: "../wwwroot/App_Plugins/UMBFY.MediaOrder",
    emptyOutDir: true,
    sourcemap: true,
    copyPublicDir: true,
    rollupOptions: {
      external: [/^@umbraco/, /^@umbraco-cms/],
    },
  },
});
