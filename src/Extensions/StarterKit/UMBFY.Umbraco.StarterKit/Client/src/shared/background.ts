import { contrastRatio, type DesignScheme } from "../api/design.api.js";
import type { BackgroundStyleValue } from "./contracts.js";

export function schemeById(schemes: DesignScheme[], id: string | undefined): DesignScheme | undefined {
  return id ? schemes.find((s) => s.id === id) : undefined;
}

/** One-line summary of a background value, e.g. "Scheme: Brand" or "Image + Dark overlay 60%". */
export function backgroundSummary(value: BackgroundStyleValue, schemes: DesignScheme[]): string {
  const name = (id?: string) => schemeById(schemes, id)?.name ?? id ?? "?";
  switch (value.kind) {
    case "scheme":
      return `Scheme: ${name(value.schemeId)}`;
    case "gradient":
      return `Gradient: ${name(value.gradient?.from)} → ${name(value.gradient?.to)}`;
    case "media":
      return value.schemeId && (value.overlayOpacity ?? 0) > 0
        ? `Image + ${name(value.schemeId)} overlay ${Math.round((value.overlayOpacity ?? 0) * 100)}%`
        : "Image";
    case "video":
      return value.schemeId && (value.overlayOpacity ?? 0) > 0
        ? `Video + ${name(value.schemeId)} overlay ${Math.round((value.overlayOpacity ?? 0) * 100)}%`
        : "Video";
    case "custom":
      return `Custom colour ${value.customColor ?? ""}`.trim();
    case "transparent":
      return "Transparent";
    case "semantic":
      return "Theme colour (older setting)";
    default:
      return "Follows the theme";
  }
}

/** Inline CSS for the editor preview of a background (theme colours from the palette when known). */
export function previewBackground(value: BackgroundStyleValue, schemes: DesignScheme[]): string {
  const base = "padding:1rem;border-radius:6px;border:1px solid #d6d9e0";
  const scheme = schemeById(schemes, value.schemeId ?? (value.kind === "gradient" ? value.gradient?.from : undefined));
  const text = scheme ? `;color:${scheme.foreground}` : "";
  switch (value.kind) {
    case "scheme":
      return `${base};background:${scheme?.background ?? "#f1f5f9"}${text}`;
    case "gradient": {
      const from = schemeById(schemes, value.gradient?.from)?.background ?? "#2563eb";
      const to = schemeById(schemes, value.gradient?.to)?.background ?? "#0f172a";
      const angle = value.gradient?.angle ?? 135;
      const css = value.gradient?.type === "radial"
        ? `radial-gradient(circle at center, ${from}, ${to})`
        : value.gradient?.type === "conic"
          ? `conic-gradient(from ${angle}deg at 50% 50%, ${from}, ${to}, ${from})`
          : `linear-gradient(${angle}deg, ${from}, ${to})`;
      return `${base};background:${css}${text}`;
    }
    case "media": {
      const overlay = scheme ? scheme.background : "#000000";
      const alpha = Math.round(Math.min(Math.max(value.overlayOpacity ?? 0, 0), 0.95) * 255).toString(16).padStart(2, "0");
      return `${base};background:linear-gradient(${overlay}${alpha},${overlay}${alpha}),linear-gradient(135deg,#94a3b8,#475569)${text || ";color:#fff"}`;
    }
    case "custom": {
      // As the website does (ColorMath.IsDark): light text on a dark colour.
      const colour = value.customColor ?? "#2563eb";
      return `${base};background:${colour};color:${contrastRatio("#ffffff", colour) > contrastRatio("#111111", colour) ? "#ffffff" : "#111111"}`;
    }
    case "transparent":
      return `${base};background:repeating-conic-gradient(#eee 0 25%, #fff 0 50%) 0 0/16px 16px`;
    default:
      return `${base};background:var(--uui-color-surface)`;
  }
}
