/** Shared helpers for Content / Button / Section Style Pickers (THEME-R05 / R07). */

export interface StylePickerOption {
  id: string;
  name: string;
  description?: string;
  isDefault?: boolean;
  missing?: boolean;
}

export function stylePickerSummary(
  mode: "inherit" | "preset" | "custom" | string | undefined,
  styleId: string | undefined,
  options: StylePickerOption[],
  inheritLabel = "Theme default",
): string {
  if (!mode || mode === "inherit" || !styleId) return inheritLabel;
  const match = options.find((o) => o.id === styleId);
  if (!match) return `Missing style (${styleId})`;
  return match.isDefault ? `${match.name} (default)` : match.name;
}

export function withInheritOption(
  options: StylePickerOption[],
  inheritId = "",
  inheritName = "Theme default",
): StylePickerOption[] {
  return [{ id: inheritId, name: inheritName, isDefault: true, description: "Follows the theme default style" }, ...options];
}

/** Which of the theme's registries a native field names (the data type's `registry` setting). */
export type StyleRegistryKind = "buttons" | "sections" | "fonts";

export function styleRegistryKind(value: string | null | undefined): StyleRegistryKind {
  if (value === "sections") return "sections";
  if (value === "fonts") return "fonts";
  return "buttons";
}

/**
 * The styles a theme offers for a field that stores a style id (V1 issue #434). Buttons fall back to the
 * built-in variants when the palette could not be loaded, so the picker is never empty; bands have no built-ins
 * to fall back to, because a theme's bands are its own.
 */
export function themeStyleOptions(
  registry: StyleRegistryKind,
  palette:
    | {
        buttonStyles?: ReadonlyArray<{ id: string; name: string }>;
        sectionStyles?: ReadonlyArray<{ id: string; name: string; isDefault?: boolean }>;
        fonts?: ReadonlyArray<{ id: string; name: string }>;
      }
    | undefined,
  builtInButtons: ReadonlyArray<{ id: string; name: string }>,
  buttonDefaultId: string,
): StylePickerOption[] {
  // A theme's fonts are its own: there is nothing built in to fall back to, so an empty library offers
  // nothing and the row simply follows the theme, which is what an empty field already means.
  if (registry === "fonts") {
    return (palette?.fonts ?? []).map((f) => ({ id: f.id, name: f.name }));
  }

  if (registry === "sections") {
    return (palette?.sectionStyles ?? []).map((s) => ({ id: s.id, name: s.name, isDefault: s.isDefault === true }));
  }

  const buttons = palette?.buttonStyles?.length ? palette.buttonStyles : builtInButtons;
  return buttons.map((b) => ({ id: b.id, name: b.name, isDefault: b.id === buttonDefaultId }));
}

/**
 * Whether a stored id names a style the theme no longer defines. Only once the options have loaded: before that
 * every id would look missing. The value is always kept — the editor is told, never corrected behind their back.
 */
export function isMissingStyle(value: string, options: StylePickerOption[], loaded: boolean): boolean {
  return loaded && value.length > 0 && !options.some((o) => o.id === value);
}
