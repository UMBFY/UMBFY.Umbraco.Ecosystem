/** Fixed-choice values (Header Design, Menu Design): option → [value, label][] and pure helpers. */

export type ChoiceCatalog = Readonly<Record<string, ReadonlyArray<readonly [string, string]>>>;
/** Fixed choices plus optional clamped numbers (e.g. Header Design glass settings). */
export type ChoiceValue = Record<string, string | boolean | number>;

/**
 * Parses a stored value (object or JSON string). Unknown options and values are dropped, so they fall
 * back to the default. `toggles` lists boolean options.
 */
export function parseChoices(raw: unknown, catalog: ChoiceCatalog, toggles: readonly string[] = ["hideOnScroll"]): ChoiceValue {
  let value: unknown = raw;
  if (typeof raw === "string") {
    try {
      value = raw.trim() ? JSON.parse(raw) : null;
    } catch {
      value = null;
    }
  }

  const source = (value && typeof value === "object" && !Array.isArray(value) ? value : {}) as Record<string, unknown>;
  const result: ChoiceValue = {};
  for (const [option, choices] of Object.entries(catalog)) {
    const v = source[option];
    if (typeof v === "string" && choices.some(([id]) => id === v)) result[option] = v;
  }

  for (const option of toggles) {
    if (typeof source[option] === "boolean") result[option] = source[option] as boolean;
  }

  return result;
}

/** Sets or clears (null = Default) one option without mutating. */
export function setChoice(value: ChoiceValue, option: string, choice: string | boolean | number | null): ChoiceValue {
  const next = { ...value };
  if (choice == null) delete next[option];
  else next[option] = choice;
  return next;
}
