import type { BusinessDiscoverySuggestionView } from "../../api/content-studio-business-discovery.api.js";
import { PROFILE_STEPS, stepFields, type ProfileFormStep } from "../business/business-profile-steps.js";

const SEPARATOR = " – ";

/**
 * Lists are stored and proposed as JSON or as one entry per line. People read and change them as plain lines:
 * "Workspace planning – We draw your office in 3D".
 */
export function readableValue(value: string | null | undefined): string {
  const text = value?.trim() ?? "";
  if (!text) return "";
  const whole = parse(text);
  if (Array.isArray(whole)) return whole.map(readableEntry).filter(Boolean).join("\n");
  if (whole && typeof whole === "object") return readableEntry(whole);
  return text
    .split("\n")
    .map((line) => {
      const entry = parse(line.trim());
      return entry && typeof entry === "object" ? readableEntry(entry) : line;
    })
    .join("\n");
}

/** Back to what the server reads: a name and a description per line for named things, plain lines for the rest. */
export function storedValue(fieldPath: string, readable: string): string {
  const kind = PROFILE_STEPS.flatMap(stepFields).find((f) => f.path === fieldPath)?.kind;
  if (kind !== "named") return readable.trim();
  return readable
    .split("\n")
    .map((line) => line.trim())
    .filter(Boolean)
    .map((line) => {
      const at = line.indexOf(SEPARATOR);
      return at < 0 ? line : JSON.stringify({ name: line.slice(0, at).trim(), description: line.slice(at + SEPARATOR.length).trim() });
    })
    .join("\n");
}

function parse(text: string): unknown {
  if (!/^[[{]/.test(text)) return undefined;
  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
}

function readableEntry(entry: unknown): string {
  if (typeof entry === "string") return entry;
  if (!entry || typeof entry !== "object") return "";
  const { name, description, text } = entry as { name?: string | null; description?: string | null; text?: string | null };
  return [name ?? text, description].filter(Boolean).join(SEPARATOR);
}

export interface SuggestionGroup {
  step: ProfileFormStep;
  suggestions: BusinessDiscoverySuggestionView[];
}

const OPEN = new Set(["Pending", "Accepted", "Edited"]);

/** Suggestions a person can still use, in the order of the form. Accepted ones that were never added are included. */
export function openSuggestions(suggestions: readonly BusinessDiscoverySuggestionView[]): SuggestionGroup[] {
  return PROFILE_STEPS.map((step) => {
    const order = stepFields(step).map((f) => f.path);
    return {
      step,
      suggestions: suggestions
        .filter((s) => order.includes(s.fieldPath) && OPEN.has(s.reviewStatus) && !!s.proposedValue?.trim())
        .sort((a, b) => order.indexOf(a.fieldPath) - order.indexOf(b.fieldPath)),
    };
  }).filter((group) => group.suggestions.length);
}

/** Chosen, but not in the profile: the field was changed in the meantime, or saving went wrong. */
export function couldNotAdd(suggestions: readonly BusinessDiscoverySuggestionView[]): BusinessDiscoverySuggestionView[] {
  return suggestions.filter((s) => s.reviewStatus === "Failed" || s.reviewStatus === "Conflict");
}

/** Fields AI found nothing about, so a person knows what is left to write. */
export function notFound(suggestions: readonly BusinessDiscoverySuggestionView[]): string[] {
  return suggestions.filter((s) => OPEN.has(s.reviewStatus) && !s.proposedValue?.trim()).map((s) => s.fieldPath);
}

/**
 * Chosen from the start: what stands on the website, when it fills an empty field or adds to a list.
 * A guess, or a text that replaces your own, is only used when a person chooses it.
 */
export function chosenFromStart(suggestion: BusinessDiscoverySuggestionView): boolean {
  if (suggestion.reviewStatus !== "Pending") return true;
  const replaces = suggestion.operationType === "set" && !!readableValue(suggestion.currentValue);
  return suggestion.evidenceClass === "SourceSupported" && suggestion.validationStatus === "valid" && !replaces;
}
