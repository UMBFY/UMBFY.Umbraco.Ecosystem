export type ColorTokenCategory =
  | "brand"
  | "surface"
  | "text"
  | "border"
  | "status"
  | "button";

export interface ColorTokenDefinition {
  id: string;
  label: string;
  category: ColorTokenCategory;
  /** Neutral light preview hex for swatches. */
  preview: string;
}

/** Color token catalog mirroring DesignTokenIds color groups. */
export const COLOR_TOKEN_CATALOG: readonly ColorTokenDefinition[] = [
  // Brand
  { id: "color.primary", label: "Primary", category: "brand", preview: "#2563EB" },
  { id: "color.primary-hover", label: "Primary Hover", category: "brand", preview: "#1D4ED8" },
  { id: "color.primary-active", label: "Primary Active", category: "brand", preview: "#1E40AF" },
  { id: "color.secondary", label: "Secondary", category: "brand", preview: "#64748B" },
  { id: "color.secondary-hover", label: "Secondary Hover", category: "brand", preview: "#475569" },
  { id: "color.accent", label: "Accent", category: "brand", preview: "#2F5D50" },
  { id: "color.accent-hover", label: "Accent Hover", category: "brand", preview: "#244A40" },
  { id: "color.accent-foreground", label: "Accent Foreground", category: "brand", preview: "#FFFFFF" },
  // Surface
  { id: "color.background", label: "Background", category: "surface", preview: "#F7F7F5" },
  { id: "color.surface", label: "Surface", category: "surface", preview: "#FFFFFF" },
  { id: "color.surface.page", label: "Page", category: "surface", preview: "#F7F7F5" },
  { id: "color.surface.primary", label: "Primary Surface", category: "surface", preview: "#FFFFFF" },
  { id: "color.surface.secondary", label: "Secondary Surface", category: "surface", preview: "#F1F5F9" },
  { id: "color.surface.elevated", label: "Elevated", category: "surface", preview: "#FFFFFF" },
  { id: "color.surface.muted", label: "Muted Surface", category: "surface", preview: "#E2E8F0" },
  { id: "color.surface.inverse", label: "Inverse", category: "surface", preview: "#0F172A" },
  // Text
  { id: "color.foreground", label: "Foreground", category: "text", preview: "#1A1A1A" },
  { id: "color.muted", label: "Muted", category: "text", preview: "#6B6B6B" },
  { id: "color.text.primary", label: "Text Primary", category: "text", preview: "#0F172A" },
  { id: "color.text.secondary", label: "Text Secondary", category: "text", preview: "#334155" },
  { id: "color.text.muted", label: "Text Muted", category: "text", preview: "#64748B" },
  { id: "color.text.inverse", label: "Text Inverse", category: "text", preview: "#F8FAFC" },
  { id: "color.text.heading", label: "Heading", category: "text", preview: "#0F172A" },
  { id: "color.text.link", label: "Link", category: "text", preview: "#2563EB" },
  { id: "color.text.link-hover", label: "Link Hover", category: "text", preview: "#1D4ED8" },
  // Border
  { id: "color.border", label: "Border", category: "border", preview: "#D9D9D4" },
  { id: "color.border.default", label: "Default", category: "border", preview: "#CBD5E1" },
  { id: "color.border.strong", label: "Strong", category: "border", preview: "#64748B" },
  { id: "color.border.subtle", label: "Subtle", category: "border", preview: "#E2E8F0" },
  { id: "color.border.focus", label: "Focus", category: "border", preview: "#2563EB" },
  // Status
  { id: "color.status.success", label: "Success", category: "status", preview: "#15803D" },
  { id: "color.status.warning", label: "Warning", category: "status", preview: "#B45309" },
  { id: "color.status.error", label: "Error", category: "status", preview: "#B91C1C" },
  { id: "color.status.info", label: "Info", category: "status", preview: "#1D4ED8" },
  // Button
  { id: "color.button.primary.bg", label: "Primary BG", category: "button", preview: "#2563EB" },
  { id: "color.button.primary.fg", label: "Primary FG", category: "button", preview: "#FFFFFF" },
  { id: "color.button.primary.hover", label: "Primary Hover", category: "button", preview: "#1D4ED8" },
  { id: "color.button.secondary.bg", label: "Secondary BG", category: "button", preview: "#F1F5F9" },
  { id: "color.button.secondary.fg", label: "Secondary FG", category: "button", preview: "#0F172A" },
  { id: "color.button.outline.border", label: "Outline Border", category: "button", preview: "#2563EB" },
  { id: "color.button.outline.fg", label: "Outline Text", category: "button", preview: "#2563EB" },
  { id: "color.button.outline.hover", label: "Outline Text (hover)", category: "button", preview: "#1D4ED8" },
  { id: "color.button.disabled.bg", label: "Disabled BG", category: "button", preview: "#E2E8F0" },
  { id: "color.button.disabled.fg", label: "Disabled FG", category: "button", preview: "#64748B" },
] as const;

export const COLOR_TOKEN_CATEGORIES: readonly ColorTokenCategory[] = [
  "brand",
  "surface",
  "text",
  "border",
  "status",
  "button",
];

export const TYPOGRAPHY_ROLES: readonly { id: string; label: string }[] = [
  { id: "type.display-xl", label: "Display XL" },
  { id: "type.display-l", label: "Display L" },
  { id: "type.h1", label: "Heading 1" },
  { id: "type.h2", label: "Heading 2" },
  { id: "type.h3", label: "Heading 3" },
  { id: "type.h4", label: "Heading 4" },
  { id: "type.h5", label: "Heading 5" },
  { id: "type.h6", label: "Heading 6" },
  { id: "type.body-large", label: "Body Large" },
  { id: "type.body", label: "Body" },
  { id: "type.body-small", label: "Body Small" },
  { id: "type.caption", label: "Caption" },
  { id: "type.label", label: "Label" },
  { id: "type.button", label: "Button" },
];

export const SPACING_PRESETS: readonly { id: string; label: string; bar: number }[] = [
  { id: "none", label: "None", bar: 0 },
  { id: "compact", label: "Compact", bar: 25 },
  { id: "comfortable", label: "Comfortable", bar: 50 },
  { id: "spacious", label: "Spacious", bar: 75 },
  { id: "extra-spacious", label: "Extra Spacious", bar: 100 },
];

export const CONTAINER_WIDTHS: readonly { id: string; label: string; width: number }[] = [
  { id: "narrow", label: "Narrow", width: 30 },
  { id: "default", label: "Default", width: 45 },
  { id: "standard", label: "Standard", width: 55 },
  { id: "wide", label: "Wide", width: 70 },
  { id: "extra-wide", label: "Extra Wide", width: 85 },
  { id: "full", label: "Full", width: 100 },
];

export const BUTTON_VARIANTS = ["primary", "secondary", "outline", "ghost", "text"] as const;
export const BUTTON_SIZES = ["small", "medium", "large"] as const;

export const RESPONSIVE_BREAKPOINTS = ["mobile", "tablet", "desktop"] as const;

export function findColorToken(id: string): ColorTokenDefinition | undefined {
  return COLOR_TOKEN_CATALOG.find((t) => t.id === id);
}
