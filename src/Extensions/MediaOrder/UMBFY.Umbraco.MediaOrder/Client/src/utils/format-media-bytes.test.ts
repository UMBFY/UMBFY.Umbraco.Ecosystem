import { describe, expect, it } from "vitest";
import { formatMediaBytes } from "./format-media-bytes.js";

describe("formatMediaBytes", () => {
  it("formats bytes below one kilobyte", () => {
    expect(formatMediaBytes(0)).toBe("0 B");
    expect(formatMediaBytes(512)).toBe("512 B");
  });

  it("formats kilobytes with one decimal place when needed", () => {
    expect(formatMediaBytes(1024)).toBe("1 KB");
    expect(formatMediaBytes(1536)).toBe("1.5 KB");
  });

  it("formats megabytes and gigabytes", () => {
    expect(formatMediaBytes(1048576)).toBe("1 MB");
    expect(formatMediaBytes(1024 ** 3 * 2.3)).toBe("2.3 GB");
  });

  it("returns an em dash for missing or invalid values", () => {
    expect(formatMediaBytes(undefined)).toBe("—");
    expect(formatMediaBytes(null)).toBe("—");
    expect(formatMediaBytes("")).toBe("—");
    expect(formatMediaBytes("nope")).toBe("—");
  });
});
