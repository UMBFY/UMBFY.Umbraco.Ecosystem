import { defineConfig } from "vite";

export default defineConfig({
  publicDir: "public",
  build: {
    lib: {
      entry: "src/bundle.manifests.ts",
      formats: ["es"],
      fileName: "umbfy-collaboration",
    },
    outDir: "../wwwroot/App_Plugins/UMBFY.Collaboration",
    emptyOutDir: true,
    // Production NuGet must not ship source maps (COL-13 package content gate).
    sourcemap: false,
    copyPublicDir: true,
    rollupOptions: {
      external: [/^@umbraco/, /^@umbraco-cms/],
    },
  },
});
