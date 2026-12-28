import { describe, expect, it } from "vitest";
import { providerOf } from "./font-picker.element.js";

describe("font picker provider", () => {
  it("opens on the provider of the stored font", () => {
    expect(providerOf("custom", [])).toBe("custom");
    expect(providerOf("lib-1", ["lib-1"])).toBe("library");
    expect(providerOf("system:sans", [])).toBe("system");
    expect(providerOf("google:inter", [])).toBe("google");
  });

  it("opens an empty or unknown value on Google Fonts, the longest list", () => {
    expect(providerOf("", [])).toBe("google");
    expect(providerOf("someday:font", [])).toBe("google");
  });
});
