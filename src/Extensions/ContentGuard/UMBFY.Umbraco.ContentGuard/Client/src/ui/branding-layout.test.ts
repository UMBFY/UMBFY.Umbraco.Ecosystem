import { describe, expect, it } from "vitest";
import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import en from "../lang/en.js";

const readSrc = (path: string): string => readFileSync(resolve(import.meta.dirname, "..", path), "utf8");

describe("Content Guard page layout", () => {
  it.each(["where-used", "impact", "content-guard-dashboard"])("%s uses the shared header and rows", (page) => {
    const src = readSrc(`components/${page}.element.ts`);
    expect(src).toContain("umbfy-feature-shell");
    expect(src).toContain("umbfy-package-header");
  });

  it("has the full page title only on its own page, not inside a content or media item", () => {
    expect(readSrc("components/content-guard-dashboard.element.ts")).toContain('mode="page"');
    expect(readSrc("components/where-used.element.ts")).toContain('mode="compact"');
    expect(readSrc("components/impact.element.ts")).toContain('mode="compact"');
  });

  it("does not repeat the brand: the pages already stand under UMBFY", () => {
    expect(JSON.stringify(en)).not.toMatch(/UMBFY (Content Guard|licen)|Powered by/i);
    expect(readSrc("ui/umbfy-feature-shell.element.ts")).not.toContain("footer");
    expect(readSrc("ui/umbfy-package-header.element.ts")).not.toMatch(/<img|brand-mark/);
  });
});
