import { beforeEach, describe, expect, it } from "vitest";
import {
  clearStoredPreferences,
  normalizeStoredPreferences,
  PREFERENCE_DIRECTION_KEY,
  PREFERENCE_FIELD_KEY,
  readStoredPreferences,
  writeStoredPreferences,
} from "./preferences.js";

describe("media sort preferences", () => {
  beforeEach(() => {
    clearStoredPreferences();
  });

  it("reads and writes valid preferences", () => {
    writeStoredPreferences(true, { field: "name", direction: "asc" });
    expect(readStoredPreferences(true)).toEqual({ field: "name", direction: "asc" });
  });

  it("falls back when stored values are invalid", () => {
    localStorage.setItem(PREFERENCE_FIELD_KEY, "updateDate");
    localStorage.setItem(PREFERENCE_DIRECTION_KEY, "sideways");
    expect(readStoredPreferences(true)).toBeUndefined();
    expect(normalizeStoredPreferences("updateDate", "desc")).toBeUndefined();
  });

  it("does not persist when rememberUserChoice is disabled", () => {
    writeStoredPreferences(false, { field: "umbracoBytes", direction: "desc" });
    expect(localStorage.getItem(PREFERENCE_FIELD_KEY)).toBeNull();
    expect(readStoredPreferences(false)).toBeUndefined();
  });
});
