import type { DesignScheme } from "../api/design.api.js";
import type { RecipeButtonStyle } from "./theme-designer.js";

/** The built-in button looks every theme has, as Button Style fields (mirrors ButtonStyleCatalog.BuiltIn). */
export const BUILT_IN_BUTTONS: ReadonlyArray<Pick<RecipeButtonStyle, "id" | "name" | "base" | "scheme">> = [
  { id: "primary", name: "Primary", base: "solid", scheme: "brand" },
  { id: "secondary", name: "Secondary", base: "solid", scheme: "soft" },
  { id: "outline", name: "Outline", base: "outline", scheme: "brand" },
  { id: "ghost", name: "Ghost", base: "ghost", scheme: "brand" },
  { id: "text", name: "Text link", base: "link", scheme: "brand" },
  { id: "destructive", name: "Destructive", base: "solid", scheme: "error" },
];

type Look = Pick<RecipeButtonStyle, "base" | "scheme"> & Partial<Pick<RecipeButtonStyle, "shape" | "size" | "case" | "weight">>;

/** Inline CSS that draws a button of this look (normal or hover) in the designer, like the site renders it. */
export function buttonLookCss(
  look: Look,
  schemes: ReadonlyArray<DesignScheme>,
  state: "normal" | "hover" = "normal",
  themeShape: "square" | "rounded" | "pill" = "rounded",
): string {
  const shape = look.shape ?? themeShape;
  const solid = look.base === "solid";
  const scheme = schemes.find((s) => s.id === look.scheme);
  const link = schemes.find((s) => s.id === "page")?.link ?? "#2563EB";
  const bg = solid ? (scheme?.background ?? "#2563EB") : "transparent";
  const fg = solid ? (scheme?.foreground ?? "#FFFFFF") : link;
  const hoverBg = solid ? (scheme?.hover ?? `color-mix(in srgb, ${bg} 82%, black)`) : `color-mix(in srgb, ${fg} 12%, transparent)`;
  return [
    `background:${state === "hover" && look.base !== "link" ? hoverBg : bg}`,
    `color:${fg}`,
    `border:1px solid ${look.base === "outline" ? fg : solid ? bg : "transparent"}`,
    `border-radius:${shape === "pill" ? "999px" : shape === "square" ? "0" : "6px"}`,
    `text-transform:${look.case === "uppercase" ? "uppercase" : "none"}`,
    look.case === "uppercase" ? "letter-spacing:.04em" : "",
    `font-weight:${look.weight === "regular" ? 400 : look.weight === "bold" ? 700 : 600}`,
    look.size === "compact" ? "padding:.3rem .7rem" : look.size === "roomy" ? "padding:.6rem 1.3rem" : "",
    look.base === "link" ? "text-decoration:underline;padding-inline:0" : "",
  ].filter(Boolean).join(";");
}

/** A theme button look by id: a style of the theme's registry or a built-in one. */
export function findButtonLook(id: string | null | undefined, styles: ReadonlyArray<RecipeButtonStyle>): Look | undefined {
  if (!id) return undefined;
  return styles.find((s) => s.id === id) ?? BUILT_IN_BUTTONS.find((b) => b.id === id);
}
