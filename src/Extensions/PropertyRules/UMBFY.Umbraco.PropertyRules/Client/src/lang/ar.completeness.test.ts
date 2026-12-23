/**
 * Keeps the translations in step. A string added to English and forgotten in Arabic would
 * otherwise reach an Arabic-language backoffice as a raw key.
 */

import { describe, expect, it } from "vitest";

import en from "./en.js";
import ar from "./ar.js";

type Dictionary = Record<string, Record<string, string>>;

function keysOf(dictionary: Dictionary): string[] {
  return Object.entries(dictionary)
    .flatMap(([area, entries]) => Object.keys(entries).map((key) => `${area}_${key}`))
    .sort();
}

describe("localization", () => {
  it("covers every English key in Arabic", () => {
    expect(keysOf(ar as unknown as Dictionary)).toEqual(keysOf(en as unknown as Dictionary));
  });

  it("leaves no string empty", () => {
    for (const [language, dictionary] of [["en", en], ["ar", ar]] as const) {
      for (const [area, entries] of Object.entries(dictionary as unknown as Dictionary)) {
        for (const [key, value] of Object.entries(entries)) {
          expect(value.trim(), `${language}: ${area}_${key}`).not.toBe("");
        }
      }
    }
  });

  it("keeps the same placeholders in both languages", () => {
    const placeholders = (value: string): string[] => value.match(/%\d+%/g)?.sort() ?? [];

    for (const [area, entries] of Object.entries(en as unknown as Dictionary)) {
      for (const [key, value] of Object.entries(entries)) {
        const translated = (ar as unknown as Dictionary)[area]?.[key] ?? "";
        expect(placeholders(translated), `${area}_${key}`).toEqual(placeholders(value));
      }
    }
  });
});
