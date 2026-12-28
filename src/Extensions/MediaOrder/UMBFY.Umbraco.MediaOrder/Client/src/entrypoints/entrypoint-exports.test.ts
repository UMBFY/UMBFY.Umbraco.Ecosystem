import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";

/**
 * Umbraco's extension element loader instantiates via `mod.default` / `mod.element`.
 * Missing default exports leave Media section views / modals blank.
 */
describe("entrypoint-loaded elements export defaults", () => {
  const root = join(dirname(fileURLToPath(import.meta.url)), "..");
  const sources = [
    "views/media-order-collections.element.ts",
    "views/media-order-insights.element.ts",
    "modals/media-order-preview.modal.element.ts",
    "modals/media-order-bulk-rename.modal.element.ts",
    "views/media-order-grid-collection-view.element.ts",
    "views/media-order-table-collection-view.element.ts",
    "collection/media-order-media-collection.element.ts",
    "modals/media-order-media-picker-modal.element.ts",
  ] as const;

  for (const relative of sources) {
    it(`${relative} declares default and element exports`, () => {
      const source = readFileSync(join(root, relative), "utf8");
      expect(source).toMatch(/export default \w+/);
      expect(source).toMatch(/export \{ \w+ as element \}/);
    });
  }
});
