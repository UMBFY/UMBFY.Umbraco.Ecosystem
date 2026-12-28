import { describe, expect, it } from "vitest";
import { describeLicenceStatus } from "./licence-status.js";

describe("licence-status", () => {
  it("reports a portal licence as active, not as unactivated", () => {
    // The case from the field: Professional edition granted through the UMBFY account, no signed
    // envelope pasted. The panel previously showed "Not activated" here.
    const result = describeLicenceStatus(false, true);

    expect(result.label).toBe("Active — UMBFY account");
    expect(result.status).toBe("Healthy");
  });

  it("names the signed licence when one is stored", () => {
    expect(describeLicenceStatus(true, false)).toEqual({
      status: "Healthy",
      label: "Active — signed licence",
    });
  });

  it("prefers the signed licence when both are present", () => {
    // It is what keeps the site licensed if connectivity goes away, so it is the useful fact.
    expect(describeLicenceStatus(true, true).label).toBe("Active — signed licence");
  });

  it("needs no licence on a development site", () => {
    expect(describeLicenceStatus(false, false, "Development").status).toBe("Healthy");
    expect(describeLicenceStatus(false, false, "Free").status).toBe("Warning");
  });

  it("warns only when neither route licenses the site", () => {
    expect(describeLicenceStatus(false, false)).toEqual({
      status: "Warning",
      label: "Not licensed",
    });
  });

  it("treats a status it has not loaded yet as unlicensed rather than active", () => {
    expect(describeLicenceStatus(undefined, undefined).status).toBe("Warning");
  });
});
