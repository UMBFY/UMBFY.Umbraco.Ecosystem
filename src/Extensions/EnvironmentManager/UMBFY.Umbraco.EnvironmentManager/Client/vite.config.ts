import { defineConfig } from "vite";

export default defineConfig({
  publicDir: "public",
  build: {
    lib: {
      entry: "src/bundle.manifests.ts",
      formats: ["es"],
      fileName: "umbfy-environment-manager",
    },
    outDir: "../wwwroot/App_Plugins/UMBFY.EnvironmentManager",
    emptyOutDir: true,
    sourcemap: false,
    copyPublicDir: true,
    rollupOptions: {
      external: [/^@umbraco/, /^@umbraco-cms/],
    },
  },
});
