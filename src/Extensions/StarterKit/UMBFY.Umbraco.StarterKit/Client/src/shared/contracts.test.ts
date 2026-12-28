import { describe, expect, it } from "vitest";
import {
  SCHEMA_VERSION,
  type ButtonStyleValue,
  type SpacingStyleValue,
  type TokenStyleValue,
  type TrackingSettingsValue,
} from "./contracts.js";
import { normalizeValue, withSchemaVersion, parseParamLines } from "./base-editor.js";

describe("property editor contracts", () => {
  it("exports stable schema version", () => {
    expect(SCHEMA_VERSION).toBe("umbfy.starterkit.property-editor-value/1");
  });

  it("normalizes inherit token values", () => {
    const value = withSchemaVersion(
      normalizeValue<TokenStyleValue>(null, {
        schemaVersion: SCHEMA_VERSION,
        mode: "inherit",
      }),
    );
    expect(value).toEqual({
      schemaVersion: SCHEMA_VERSION,
      mode: "inherit",
    });
  });

  it("parses JSON string values", () => {
    const raw = JSON.stringify({
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      tokenId: "color.primary",
    } satisfies TokenStyleValue);
    const value = normalizeValue<TokenStyleValue>(raw, {
      schemaVersion: SCHEMA_VERSION,
      mode: "inherit",
    });
    expect(value.mode).toBe("preset");
    expect(value.tokenId).toBe("color.primary");
  });

  it("supports spacing and button shapes", () => {
    const spacing: SpacingStyleValue = {
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      preset: "comfortable",
    };
    const button: ButtonStyleValue = {
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      variant: "primary",
      size: "medium",
    };
    expect(spacing.preset).toBe("comfortable");
    expect(button.variant).toBe("primary");
  });

  it("parses tracking parameter lines", () => {
    const params = parseParamLines("cta=hero\nsection=top\n");
    expect(params).toEqual({ cta: "hero", section: "top" });
    const tracking: TrackingSettingsValue = {
      schemaVersion: SCHEMA_VERSION,
      enabled: true,
      eventName: "click",
      eventParameters: params,
    };
    expect(tracking.enabled).toBe(true);
  });
});
