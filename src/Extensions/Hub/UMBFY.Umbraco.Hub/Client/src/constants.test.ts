import { describe, expect, it } from "vitest";
import { UMBFY_BRAND_HREF, UMBFY_COMPACT_LOGO_SRC, UMBFY_LOGO_SRC } from "./constants.js";

describe("UMBFY Hub brand assets", () => {
  it("exposes compact logo and public brand link", () => {
    expect(UMBFY_COMPACT_LOGO_SRC).toContain("umbfy-footer-compact-logo.png");
    expect(UMBFY_LOGO_SRC).toContain("umbfy-logo.png");
    expect(UMBFY_BRAND_HREF).toMatch(/^https:\/\//);
  });
});
