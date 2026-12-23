import { defineConfig } from "vite";

export default defineConfig({
  publicDir: "public",
  build: {
    lib: {
      entry: "src/bundle.manifests.ts",
      formats: ["es"],
      fileName: "umbfy-property-rules",
    },
    outDir: "../wwwroot/App_Plugins/UMBFY.PropertyRules",
    emptyOutDir: true,
    sourcemap: false,
    copyPublicDir: true,
    rollupOptions: {
      // Umbraco supplies its own backoffice modules at runtime; bundling them
      // would ship a second copy of the framework and break context sharing.
      external: [/^@umbraco/, /^@umbraco-cms/],
    },
  },
});
