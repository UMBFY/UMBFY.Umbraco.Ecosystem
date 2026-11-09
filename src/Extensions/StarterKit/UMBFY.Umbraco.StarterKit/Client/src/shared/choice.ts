/** One option of the Choice editor. */
export interface ChoiceOption {
  value: string;
  label: string;
}

/**
 * Parses the Choice editor's `items` configuration: "value|Label" entries separated by commas or new lines
 * ("16:9|Widescreen 16:9, 4:3|Classic 4:3"). A missing label repeats the value. Duplicates keep the first.
 */
export function choiceOptions(raw: unknown): ChoiceOption[] {
  const text = Array.isArray(raw) ? raw.join(",") : typeof raw === "string" ? raw : "";
  const seen = new Set<string>();
  const options: ChoiceOption[] = [];
  for (const entry of text.split(/[,\n]/)) {
    const [value, ...label] = entry.split("|");
    const v = value.trim();
    if (!v || seen.has(v)) continue;
    seen.add(v);
    options.push({ value: v, label: label.join("|").trim() || v });
  }
  return options;
}

/** Whether a stored value is one of the options (an older free-text value is kept and shown as "custom"). */
export function isKnownChoice(options: ChoiceOption[], value: string | undefined): boolean {
  return !!value && options.some((o) => o.value === value);
}
