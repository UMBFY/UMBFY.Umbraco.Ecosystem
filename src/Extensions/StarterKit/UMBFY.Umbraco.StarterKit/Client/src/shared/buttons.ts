import type { DesignButtonPreview, DesignButtonStyle, DesignScheme } from "../api/design.api.js";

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

export type ButtonLook = {
  base?: string | null;
  scheme?: string | null;
  shape?: string | null;
  case?: string | null;
  weight?: string | null;
  /** V1 issue #434: colours the server already resolved, including a gradient fill. */
  preview?: DesignButtonPreview | null;
};

type SchemeLike = Pick<DesignScheme, "id" | "background" | "foreground"> & { link?: string };

function shade(hex: string, amount: number): string {
  const raw = hex.replace("#", "");
  if (!/^[0-9a-fA-F]{6}$/.test(raw)) return hex;
  const n = (i: number) => Math.min(255, Math.max(0, parseInt(raw.slice(i, i + 2), 16) + amount));
  const h = (v: number) => v.toString(16).padStart(2, "0");
  return `#${h(n(0))}${h(n(2))}${h(n(4))}`;
}

function radius(shape: string | null | undefined): string {
  if (shape === "pill") return "999px";
  if (shape === "square") return "0";
  if (shape === "rounded") return "8px";
  return "6px";
}

/** Inline CSS for a button look (Theme Designer or block picker). */
export function buttonLookStyle(
  style: ButtonLook | undefined,
  schemes: SchemeLike[],
  size: string,
  state: "normal" | "hover" = "normal",
): string {
  const scheme = schemes.find((s) => s.id === (style?.scheme ?? "brand"));
  const link = schemes.find((s) => s.id === "page")?.link ?? "#2563eb";
  let bg = scheme?.background ?? "#2563eb";
  const fg = scheme?.foreground ?? "#ffffff";
  if (state === "hover" && style?.base !== "link" && style?.base !== "ghost") {
    bg = shade(bg, -28);
  }
  const common = [
    "display:inline-flex",
    "align-items:center",
    `border-radius:${radius(style?.shape)}`,
    `font-weight:${style?.weight === "bold" ? 700 : style?.weight === "semibold" ? 600 : 600}`,
    `padding:${PADDING[size] ?? PADDING.medium}`,
    `text-transform:${style?.case === "uppercase" ? "uppercase" : "none"}`,
  ].join(";");
  // V1 issue #434: a style whose colours the server resolved is drawn in those colours, so a gradient fill or a
  // hand-picked hover shows here exactly as it will render. Anything the style leaves unset still falls back to
  // what its kind derives below.
  const resolved: DesignButtonPreview | null | undefined = style?.preview;
  if (resolved) {
    const fill = state === "hover" ? resolved.hoverBackground : resolved.background;
    const ink = state === "hover" ? resolved.hoverText : resolved.text;
    const edge = state === "hover" ? resolved.hoverBorder : resolved.border;
    if (fill || ink || edge) {
      return [
        common,
        `background:${fill ?? "transparent"}`,
        `color:${ink ?? link}`,
        `border:1px solid ${edge ?? "transparent"}`,
        ...(style?.base === "link" ? ["padding-inline:0"] : []),
      ].join(";");
    }
  }

  switch (style?.base) {
    case "outline":
      return `${common};background:${state === "hover" ? "color-mix(in srgb, " + link + " 12%, transparent)" : "transparent"};color:${link};border:1px solid ${link}`;
    case "ghost":
      return `${common};background:${state === "hover" ? "color-mix(in srgb, " + link + " 10%, transparent)" : "transparent"};color:${link};border:1px solid transparent`;
    case "link":
      return `${common};background:transparent;color:${link};border:1px solid transparent;text-decoration:${state === "hover" ? "none" : "underline"};padding-inline:0`;
    default:
      return `${common};background:${bg};color:${fg};border:1px solid ${bg}`;
  }
}

/** Inline preview CSS of a button style with the theme's scheme colours (fallbacks when the palette is unknown). */
export function buttonPreviewStyle(style: DesignButtonStyle | undefined, schemes: DesignScheme[], size: string): string {
  return buttonLookStyle(style, schemes, size, "normal");
}

/** Hover twin for the same style. */
export function buttonHoverPreviewStyle(style: DesignButtonStyle | undefined, schemes: DesignScheme[], size: string): string {
  return buttonLookStyle(style, schemes, size, "hover");
}
