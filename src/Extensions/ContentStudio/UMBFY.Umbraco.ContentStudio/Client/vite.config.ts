import { defineConfig } from "vite";

/**
 * Emits the backoffice package into the Razor Class Library wwwroot so
 * `dotnet build` / `dotnet pack` publish static web assets under:
 * /App_Plugins/UMBFY.ContentStudio/
 */
export default defineConfig({
  publicDir: "public",
  build: {
    lib: {
      entry: "src/bundle.manifests.ts",
      formats: ["es"],
      fileName: "umbfy-content-studio",
    },
    outDir: "../wwwroot/App_Plugins/UMBFY.ContentStudio",
    emptyOutDir: true,
    sourcemap: false,
    copyPublicDir: true,
    rollupOptions: {
      external: [/^@umbraco/, /^@umbraco-cms/],
    },
  },
});
