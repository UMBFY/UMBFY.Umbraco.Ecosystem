import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION, type StyleValueMode } from "./contracts.js";

/** Parse PE value that may arrive as object or JSON string. */
export function normalizeValue<T extends object>(
  raw: unknown,
  fallback: T,
): T {
  if (raw == null || raw === "") {
    return { ...fallback };
  }

  if (typeof raw === "string") {
    try {
      const parsed: unknown = JSON.parse(raw);
      if (parsed && typeof parsed === "object" && !Array.isArray(parsed)) {
        return { ...fallback, ...(parsed as T) };
      }
    } catch {
      return { ...fallback };
    }
    return { ...fallback };
  }

  if (typeof raw === "object" && !Array.isArray(raw)) {
    return { ...fallback, ...(raw as T) };
  }

  return { ...fallback };
}

export function withSchemaVersion<T extends { schemaVersion?: string }>(
  value: T,
): T & { schemaVersion: string } {
  return {
    ...value,
    schemaVersion: value.schemaVersion || SCHEMA_VERSION,
  };
}

export function emitChange(host: EventTarget, valueSetter: () => void): void {
  valueSetter();
  host.dispatchEvent(new UmbChangeEvent());
}

export function modeLabel(mode: StyleValueMode): string {
  switch (mode) {
    case "inherit":
      return "Inherit";
    case "preset":
      return "Preset";
    case "custom":
      return "Custom";
    default:
      return mode;
  }
}

export function parseParamLines(text: string): Record<string, string> {
  const result: Record<string, string> = {};
  for (const line of text.split(/\r?\n/)) {
    const trimmed = line.trim();
    if (!trimmed) continue;
    const eq = trimmed.indexOf("=");
    if (eq <= 0) continue;
    const key = trimmed.slice(0, eq).trim();
    const val = trimmed.slice(eq + 1).trim();
    if (key) result[key] = val;
  }
  return result;
}

export function formatParamLines(params: Record<string, string> | undefined): string {
  if (!params) return "";
  return Object.entries(params)
    .map(([k, v]) => `${k}=${v}`)
    .join("\n");
}
