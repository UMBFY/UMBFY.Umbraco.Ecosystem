import { describe, expect, it } from "vitest";
import type { HubPackageDto } from "../api/hub.api.js";

export function selectPackageCards(packages: HubPackageDto[]): HubPackageDto[] {
  return packages;
}

export function documentationActionVisible(pkg: HubPackageDto): boolean {
  return Boolean(pkg.documentationUrl?.trim());
}

export function hubViewState(options: {
  loading: boolean;
  error: boolean;
  packages: HubPackageDto[];
}): "loading" | "error" | "empty" | "list" {
  if (options.loading) {
    return "loading";
  }
  if (options.error) {
    return "error";
  }
  if (options.packages.length === 0) {
    return "empty";
  }
  return "list";
}

describe("hub view state helpers", () => {
  const sample: HubPackageDto = {
    id: "UMBFY.Umbraco.MediaOrder",
    name: "Media Order",
    description: "Sort media",
    version: "0.1.0",
    status: "Active",
    capabilities: ["Documentation"],
    documentationUrl: "https://docs.umbfy.com/media-order/",
  };

  it("reports loading, empty, error, and list states", () => {
    expect(hubViewState({ loading: true, error: false, packages: [] })).toBe("loading");
    expect(hubViewState({ loading: false, error: true, packages: [] })).toBe("error");
    expect(hubViewState({ loading: false, error: false, packages: [] })).toBe("empty");
    expect(hubViewState({ loading: false, error: false, packages: [sample] })).toBe("list");
  });

  it("shows documentation action only when URL exists", () => {
    expect(documentationActionVisible(sample)).toBe(true);
    expect(
      documentationActionVisible({
        ...sample,
        documentationUrl: null,
      }),
    ).toBe(false);
    expect(
      documentationActionVisible({
        ...sample,
        documentationUrl: "   ",
      }),
    ).toBe(false);
  });

  it("renders package list from registry data only", () => {
    expect(selectPackageCards([sample]).map((pkg) => pkg.id)).toEqual([
      "UMBFY.Umbraco.MediaOrder",
    ]);
  });
});
