import { defineConfig } from "vite";

/**
 * Emits the backoffice package into the Razor Class Library wwwroot so
 * `dotnet build` / `dotnet pack` publish static web assets under:
 * /App_Plugins/UMBFY.StarterKit/
 */
export default defineConfig({
  publicDir: "public",
  build: {
    lib: {
      entry: "src/bundle.manifests.ts",
      formats: ["es"],
      fileName: "umbfy-starter-kit",
    },
    outDir: "../wwwroot/App_Plugins/UMBFY.StarterKit",
    emptyOutDir: true,
    // Commercial package: maps would ship the TypeScript source (sourcesContent) in the NuGet package, as Hub,
    // Collaboration and the other paid packages already avoid.
    sourcemap: false,
    copyPublicDir: true,
    rollupOptions: {
      external: [/^@umbraco/, /^@umbraco-cms/],
    },
  },
});
