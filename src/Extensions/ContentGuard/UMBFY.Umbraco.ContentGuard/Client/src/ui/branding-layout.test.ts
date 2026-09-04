import { describe, expect, it } from "vitest";
import { readFileSync } from "node:fs";
import { resolve } from "node:path";

const root = resolve(import.meta.dirname, "..");

function readSrc(relativePath: string): string {
  return readFileSync(resolve(root, relativePath), "utf8");
}

describe("UMBFY feature branding layout", () => {
  it("Where Used / Impact / Content Health use feature shell without header attribution", () => {
    const whereUsed = readSrc("components/where-used.element.ts");
    const impact = readSrc("components/impact.element.ts");
    const health = readSrc("components/content-guard-dashboard.element.ts");

    for (const src of [whereUsed, impact, health]) {
      expect(src).toContain("umbfy-feature-shell");
      expect(src).toContain("umbfy-package-header");
      expect(src).not.toContain("show-attribution");
    }
  });

  it("package header no longer renders inline Powered by UMBFY", () => {
    const header = readSrc("ui/umbfy-package-header.element.ts");
    expect(header).not.toContain("showAttribution");
    expect(header).not.toContain("show-attribution");
    expect(header).not.toContain("contentGuard_brand_poweredBy");
    expect(header).toContain("umbfy-brand-mark");
  });

  it("feature shell footer includes UMBFY logo attribution at bottom", () => {
    const shell = readSrc("ui/umbfy-feature-shell.element.ts");
    expect(shell).toContain("umbfy-brand-mark");
    expect(shell).toContain("contentGuard_brand_poweredBy");
    expect(shell).toContain("margin-top: auto");
    expect(shell).toContain("min-height: 100%");
    expect(shell).not.toContain("position: fixed");
    expect(shell).not.toContain("avatars.githubusercontent.com");
  });

  it("brand mark uses local UMBFY logo asset", () => {
    const mark = readSrc("ui/umbfy-brand-mark.element.ts");
    expect(mark).toContain("UMBFY_BRAND_MARK_SRC");
    expect(mark).not.toContain("UMBFY_PACKAGE_ICON_SRC");
    expect(mark).not.toContain("avatars.githubusercontent.com");
  });
});
