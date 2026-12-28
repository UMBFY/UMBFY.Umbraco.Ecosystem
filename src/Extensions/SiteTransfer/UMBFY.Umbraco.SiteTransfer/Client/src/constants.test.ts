import { describe, expect, it } from "vitest";
import {
  UMBFY_EM_ICON_SRC,
  UMBFY_EM_LEGACY_REDIRECTS,
  UMBFY_EM_PACKAGE_VERSION,
  UMBFY_EM_PRIMARY_NAV_ALIASES,
  UMBFY_SITE_TRANSFER_SECTION_ALIAS,
} from "./constants.js";

describe("constants", () => {
  it("uses UMBFY Site Transfer section alias", () => {
    expect(UMBFY_SITE_TRANSFER_SECTION_ALIAS).toBe("UMBFY.SiteTransfer.Section");
  });

  it("exposes package branding constants", () => {
    expect(UMBFY_EM_PACKAGE_VERSION).toMatch(/^1\./);
    expect(UMBFY_EM_ICON_SRC).toContain("UMBFY.SiteTransfer");
  });

  it("defines exactly four primary nav aliases", () => {
    expect(UMBFY_EM_PRIMARY_NAV_ALIASES).toHaveLength(4);
    expect(UMBFY_EM_LEGACY_REDIRECTS.compare).toBe("sync-deploy");
    expect(UMBFY_EM_LEGACY_REDIRECTS.deployments).toBe("activity");
  });
});
