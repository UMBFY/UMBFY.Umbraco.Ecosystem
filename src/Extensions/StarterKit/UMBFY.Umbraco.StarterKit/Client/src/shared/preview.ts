/**
 * Shared live-preview helpers for the Visual Block Editor and Theme Designer.
 * Device widths, page URLs, origin-safe messaging, debounce, and panel-ratio prefs.
 */

export type PreviewDevice = "desktop" | "tablet" | "mobile";

/** Logical CSS widths used to scale the preview iframe stage. */
export const PREVIEW_DEVICE_WIDTH: Readonly<Record<PreviewDevice, number>> = {
  desktop: 1280,
  tablet: 820,
  mobile: 390,
};

export const PREVIEW_DEVICES: readonly { id: PreviewDevice; label: string }[] = [
  { id: "desktop", label: "Desktop" },
  { id: "tablet", label: "Tablet" },
  { id: "mobile", label: "Mobile" },
];

/** Query flag that enables the Visual Editor highlight/select script in the page head. */
export const VISUAL_EDIT_QUERY_KEY = "umbfyVisualEdit";

export const PREVIEW_MESSAGE = {
  themeCss: "umbfy-theme-preview",
  visualSelect: "umbfy-visual-select",
  visualReady: "umbfy-visual-ready",
  visualPatch: "umbfy-visual-patch",
} as const;

export type ThemePreviewMessage = {
  type: typeof PREVIEW_MESSAGE.themeCss;
  css: string;
  fontsHref?: string | null;
};

export type VisualSelectMessage = {
  type: typeof PREVIEW_MESSAGE.visualSelect;
  blockKey?: string | null;
  component?: string | null;
  label?: string | null;
};

export type VisualReadyMessage = {
  type: typeof PREVIEW_MESSAGE.visualReady;
};

/** Immediate client-side text patches (no server round-trip). */
export type VisualPatchMessage = {
  type: typeof PREVIEW_MESSAGE.visualPatch;
  headingText?: string;
  eyebrowText?: string;
  descriptionHtml?: string;
};

export type PreviewMessage = ThemePreviewMessage | VisualSelectMessage | VisualReadyMessage | VisualPatchMessage;

const PANEL_RATIO_KEY = "umbfy.preview.panelRatio";
const MIN_EDITOR_RATIO = 0.22;
const MAX_EDITOR_RATIO = 0.45;
const DEFAULT_EDITOR_RATIO = 0.3;

/** Adds or replaces a query parameter on a page URL (absolute or relative). */
export function withPreviewQuery(pageUrl: string, queryKey: string, value: string): string {
  const url = new URL(pageUrl, typeof window !== "undefined" ? window.location.origin : "https://localhost/");
  url.searchParams.set(queryKey, value);
  return url.toString();
}

/** Published-page preview URL with the Visual Edit highlight script enabled. */
export function visualEditPreviewUrl(pageUrl: string): string {
  return withPreviewQuery(pageUrl, VISUAL_EDIT_QUERY_KEY, "1");
}

/** True when the message came from the iframe's contentWindow (not another frame). */
export function isTrustedPreviewSource(event: MessageEvent, frame: HTMLIFrameElement | null | undefined): boolean {
  return !!frame?.contentWindow && event.source === frame.contentWindow;
}

/** Narrow unknown postMessage payloads to known UMBFY preview contracts. */
export function parsePreviewMessage(data: unknown): PreviewMessage | null {
  if (!data || typeof data !== "object" || Array.isArray(data)) return null;
  const type = (data as { type?: unknown }).type;
  if (type === PREVIEW_MESSAGE.themeCss) {
    const css = (data as { css?: unknown }).css;
    if (typeof css !== "string") return null;
    const fontsHref = (data as { fontsHref?: unknown }).fontsHref;
    return {
      type: PREVIEW_MESSAGE.themeCss,
      css,
      fontsHref: fontsHref == null ? null : typeof fontsHref === "string" ? fontsHref : null,
    };
  }
  if (type === PREVIEW_MESSAGE.visualSelect) {
    const blockKey = (data as { blockKey?: unknown }).blockKey;
    const component = (data as { component?: unknown }).component;
    const label = (data as { label?: unknown }).label;
    return {
      type: PREVIEW_MESSAGE.visualSelect,
      blockKey: typeof blockKey === "string" ? blockKey : null,
      component: typeof component === "string" ? component : null,
      label: typeof label === "string" ? label : null,
    };
  }
  if (type === PREVIEW_MESSAGE.visualReady) {
    return { type: PREVIEW_MESSAGE.visualReady };
  }
  if (type === PREVIEW_MESSAGE.visualPatch) {
    const headingText = (data as { headingText?: unknown }).headingText;
    const eyebrowText = (data as { eyebrowText?: unknown }).eyebrowText;
    const descriptionHtml = (data as { descriptionHtml?: unknown }).descriptionHtml;
    return {
      type: PREVIEW_MESSAGE.visualPatch,
      headingText: typeof headingText === "string" ? headingText : undefined,
      eyebrowText: typeof eyebrowText === "string" ? eyebrowText : undefined,
      descriptionHtml: typeof descriptionHtml === "string" ? descriptionHtml : undefined,
    };
  }
  return null;
}

/**
 * Post a typed message to the preview iframe.
 * Prefer an explicit origin; for srcdoc canvases use the parent window origin.
 * Never falls back to unrestricted "*" when a safer origin is known.
 */
export function postToPreview(
  frame: HTMLIFrameElement | null | undefined,
  message: PreviewMessage,
  targetOrigin?: string,
): void {
  const win = frame?.contentWindow;
  if (!win) return;
  let origin = targetOrigin;
  if (!origin) {
    const src = frame?.getAttribute("src") || frame?.src || "";
    if (src.startsWith("http://") || src.startsWith("https://")) {
      try {
        origin = new URL(src, window.location.origin).origin;
      } catch {
        origin = window.location.origin;
      }
    } else {
      // srcdoc / blob / about:blank canvases — same browsing context origin.
      origin = window.location.origin;
    }
  }
  win.postMessage(message, origin);
}

/** Debounce a callback; returns a cancel function. */
export function debounce<T extends unknown[]>(
  fn: (...args: T) => void,
  delayMs: number,
): ((...args: T) => void) & { cancel: () => void } {
  let timer: ReturnType<typeof setTimeout> | undefined;
  const wrapped = ((...args: T) => {
    if (timer !== undefined) clearTimeout(timer);
    timer = setTimeout(() => {
      timer = undefined;
      fn(...args);
    }, delayMs);
  }) as ((...args: T) => void) & { cancel: () => void };
  wrapped.cancel = () => {
    if (timer !== undefined) clearTimeout(timer);
    timer = undefined;
  };
  return wrapped;
}

/** Clamp and persist the editor panel ratio (0–1 of total width). */
export function loadEditorPanelRatio(storage: Pick<Storage, "getItem"> | null | undefined = typeof localStorage !== "undefined" ? localStorage : null): number {
  const raw = storage?.getItem(PANEL_RATIO_KEY);
  const n = raw ? Number.parseFloat(raw) : Number.NaN;
  return clampEditorRatio(Number.isFinite(n) ? n : DEFAULT_EDITOR_RATIO);
}

export function saveEditorPanelRatio(
  ratio: number,
  storage: Pick<Storage, "setItem"> | null | undefined = typeof localStorage !== "undefined" ? localStorage : null,
): number {
  const clamped = clampEditorRatio(ratio);
  try {
    storage?.setItem(PANEL_RATIO_KEY, String(clamped));
  } catch {
    /* private mode / quota */
  }
  return clamped;
}

export function clampEditorRatio(ratio: number): number {
  if (!Number.isFinite(ratio)) return DEFAULT_EDITOR_RATIO;
  return Math.min(MAX_EDITOR_RATIO, Math.max(MIN_EDITOR_RATIO, ratio));
}

/** Fit a device viewport into a stage width (returns CSS scale 0–1). */
export function previewScale(stageWidth: number, device: PreviewDevice, padding = 24): number {
  const target = PREVIEW_DEVICE_WIDTH[device];
  if (stageWidth <= 0 || target <= 0) return 1;
  return Math.min(1, (stageWidth - padding) / target);
}

/** Friendly labels for Starter Kit element type aliases. */
export const VISUAL_EDITOR_COMPONENT_LABELS: Readonly<Record<string, string>> = {
  umbfyHero: "Hero",
  umbfyTextSection: "Text Section",
  umbfyFeatureGrid: "Feature Grid",
  umbfyCardGrid: "Card Grid",
  umbfyContentMedia: "Content and Media",
  umbfyCtaBanner: "CTA Banner",
  umbfyFaq: "FAQ",
  umbfyTestimonials: "Testimonials",
  umbfyStatistics: "Statistics",
  umbfyLogoCloud: "Logo Cloud",
  umbfyPricing: "Pricing",
  umbfyImageGallery: "Image Gallery",
  umbfyIconList: "Icon List",
  umbfyRelatedContent: "Related Content",
  umbfyVideoEmbed: "Video Embed",
  umbfyTabs: "Tabs",
  umbfyTeam: "Team",
  umbfyProcess: "Process",
  umbfyCountdown: "Countdown",
  umbfySchedule: "Schedule",
  umbfyCaseStudy: "Case Study",
};

/** Element type aliases that open the Visual Block Editor. */
export const VISUAL_EDITOR_CONTENT_ALIASES = Object.keys(VISUAL_EDITOR_COMPONENT_LABELS);

export function visualEditorLabel(alias: string | undefined | null, fallback?: string | null): string {
  if (alias && VISUAL_EDITOR_COMPONENT_LABELS[alias]) return VISUAL_EDITOR_COMPONENT_LABELS[alias];
  if (fallback && fallback.trim()) return fallback.trim();
  if (alias?.startsWith("umbfy") && alias.length > 5) return alias.slice(5);
  return alias || "Block";
}

/** data-umbfy-component slug from an element alias (umbfyHero → hero). */
export function componentSlug(alias: string | undefined | null): string | null {
  if (!alias) return null;
  const known: Record<string, string> = {
    umbfyHero: "hero",
    umbfyTextSection: "text-section",
    umbfyFeatureGrid: "feature-grid",
    umbfyCardGrid: "card-grid",
    umbfyContentMedia: "content-media",
    umbfyCtaBanner: "cta-banner",
    umbfyFaq: "faq",
    umbfyTestimonials: "testimonials",
    umbfyStatistics: "statistics",
    umbfyLogoCloud: "logo-cloud",
    umbfyPricing: "pricing",
    umbfyImageGallery: "image-gallery",
    umbfyIconList: "icon-list",
    umbfyRelatedContent: "related-content",
    umbfyVideoEmbed: "video-embed",
    umbfyTabs: "tabs",
    umbfyTeam: "team",
    umbfyProcess: "process",
    umbfyCountdown: "countdown",
    umbfySchedule: "schedule",
    umbfyCaseStudy: "case-study",
  };
  return known[alias] ?? null;
}
