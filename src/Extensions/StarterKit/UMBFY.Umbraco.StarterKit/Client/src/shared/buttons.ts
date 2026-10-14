import type { DesignButtonStyle, DesignScheme } from "../api/design.api.js";

/** The built-in button styles (kept in sync with ButtonStyleCatalog.BuiltIn on the server). */
export const BUILT_IN_BUTTON_STYLES: DesignButtonStyle[] = [
  { id: "primary", name: "Primary", builtIn: true, base: "solid", scheme: "brand" },
  { id: "secondary", name: "Secondary", builtIn: true, base: "solid", scheme: "soft" },
  { id: "outline", name: "Outline", builtIn: true, base: "outline", scheme: null },
  { id: "ghost", name: "Ghost", builtIn: true, base: "ghost", scheme: null },
  { id: "text", name: "Text link", builtIn: true, base: "link", scheme: null },
  { id: "destructive", name: "Destructive", builtIn: true, base: "solid", scheme: "error" },
];

const PADDING: Record<string, string> = { small: "0.3rem 0.75rem", medium: "0.5rem 1.1rem", large: "0.7rem 1.5rem" };

/** Inline preview CSS of a button style with the theme's scheme colours (fallbacks when the palette is unknown). */
export function buttonPreviewStyle(style: DesignButtonStyle | undefined, schemes: DesignScheme[], size: string): string {
  const scheme = schemes.find((s) => s.id === (style?.scheme ?? "brand"));
  const link = schemes.find((s) => s.id === "page")?.link ?? "#2563eb";
  const bg = scheme?.background ?? "#2563eb";
  const fg = scheme?.foreground ?? "#ffffff";
  const common = `display:inline-flex;align-items:center;border-radius:6px;font-weight:600;padding:${PADDING[size] ?? PADDING.medium}`;
  switch (style?.base) {
    case "outline":
      return `${common};background:transparent;color:${link};border:1px solid ${link}`;
    case "ghost":
      return `${common};background:transparent;color:${link};border:1px solid transparent`;
    case "link":
      return `${common};background:transparent;color:${link};border:1px solid transparent;text-decoration:underline;padding-inline:0`;
    default:
      return `${common};background:${bg};color:${fg};border:1px solid ${bg}`;
  }
}
