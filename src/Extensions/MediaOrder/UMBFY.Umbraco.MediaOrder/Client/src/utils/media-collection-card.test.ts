import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import { hasMediaCollectionCard } from "./media-collection-card.js";

describe("media collection card", () => {
  it("uses Umbraco's card only when one is registered for media", () => {
    expect(hasMediaCollectionCard([])).toBe(false);
    expect(hasMediaCollectionCard([{ forEntityTypes: ["document"] }, {}])).toBe(false);
    expect(hasMediaCollectionCard([{ forEntityTypes: ["media", "media-placeholder"] }])).toBe(true);
  });
});

describe("Umbraco 17.0 compatibility", () => {
  it("never imports backoffice exports that 17.0 does not have", () => {
    // Types come from a newer 17.x, so the compiler can't catch this; a missing export blanks the whole view.
    const src = join(import.meta.dirname, "..");
    const importing = (readdirSync(src, { recursive: true }) as string[])
      .filter((file) => file.endsWith(".ts") && !file.endsWith(".test.ts"))
      .filter((file) => readFileSync(join(src, file), "utf8").includes("UmbCollectionViewElementBase"));
    expect(importing).toEqual([]);
  });
});
