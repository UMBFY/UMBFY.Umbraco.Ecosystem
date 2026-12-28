import { css, html, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import type { DesignScheme } from "../api/design.api.js";
import type { ThemeColorChoice } from "../api/theme-designer.api.js";
import type { RecipeFooterAppearance, RecipeHeaderAppearance } from "./theme-designer.js";

/**
 * Header and footer mini mock-ups for the Theme Designer: a small drawing of the bar, links, dropdown, sticky bar,
 * footer, bottom bar and newsletter in the colours the site will get. Each part is a button that opens its fields,
 * so editors pick "the dropdown" instead of reading a list of twenty settings.
 */

export type HeaderRegion = "bar" | "links" | "dropdown" | "sticky" | "button";
export type FooterRegion = "footer" | "text" | "links" | "bottom" | "newsletter";

export interface ChromePalette {
  schemes: ReadonlyArray<DesignScheme>;
  colors: ReadonlyArray<ThemeColorChoice>;
}

const scheme = (p: ChromePalette, id: string | null | undefined) => (id ? p.schemes.find((s) => s.id === id) : undefined);
const token = (p: ChromePalette, id: string) => p.colors.find((c) => c.id === id)?.value;

/** The colour a surface field paints (scheme background, theme colour or hex), else the fallback. */
export function surfaceColour(p: ChromePalette, value: string | null | undefined, fallback: string): string {
  if (!value) return fallback;
  if (value === "transparent") return "transparent";
  if (value === "solid" || value === "inherit") return scheme(p, "page")?.background ?? "#FFFFFF";
  return scheme(p, value)?.background ?? (value.startsWith("color.") ? token(p, value) : undefined) ?? (value.startsWith("#") ? value : fallback);
}

/** The colour a text field gives (scheme text, theme colour or hex), else the fallback. */
export function textColour(p: ChromePalette, value: string | null | undefined, fallback: string): string {
  if (!value) return fallback;
  return scheme(p, value)?.foreground ?? (value.startsWith("color.") ? token(p, value) : undefined) ?? (value.startsWith("#") ? value : fallback);
}

/** Readable text of a scheme picked for a surface, if it is one. */
const surfaceText = (p: ChromePalette, value: string | null | undefined) => scheme(p, value)?.foreground;

export interface HeaderColours {
  bar: string;
  barText: string;
  link: string;
  hover: string;
  active: string;
  dropdown: string;
  dropdownText: string;
  sticky: string;
  stickyText: string;
  logoFilter: string;
}

/** What the site's header looks like with these Theme › Header choices (mirrors ChromeAppearanceCss). */
export function headerColours(h: RecipeHeaderAppearance | null | undefined, p: ChromePalette): HeaderColours {
  const page = scheme(p, "page");
  const surface = scheme(p, "surface") ?? page;
  const primary = token(p, "color.primary") ?? "#2563EB";
  const text = token(p, "color.text.primary") ?? page?.foreground ?? "#0F172A";
  const v = h ?? {};
  const bar = surfaceColour(p, v.background, surface?.background ?? "#FFFFFF");
  const barText = surfaceText(p, v.background) ?? text;
  const link = textColour(p, v.navText, barText);
  const dropdownText = textColour(p, v.dropdownText, surfaceText(p, v.dropdownBackground) ?? text);
  const stickyText = textColour(p, v.stickyNavText, surfaceText(p, v.stickyBackground) ?? link);
  return {
    bar: bar === "transparent" ? "transparent" : bar,
    barText,
    link,
    hover: textColour(p, v.navHover, primary),
    active: textColour(p, v.navActive, primary),
    dropdown: surfaceColour(p, v.dropdownBackground, surface?.background ?? "#FFFFFF"),
    dropdownText,
    sticky: surfaceColour(p, v.stickyBackground, bar === "transparent" ? surface?.background ?? "#FFFFFF" : bar),
    stickyText,
    logoFilter: v.logoVariant === "light" ? "brightness(0) invert(1)" : v.logoVariant === "dark" ? "brightness(0)" : "none",
  };
}

export interface FooterColours {
  footer: string;
  text: string;
  heading: string;
  link: string;
  linkHover: string;
  muted: string;
  bottom: string;
  bottomText: string;
  newsletter: string;
  newsletterText: string;
}

/** What the site's footer looks like with these Theme › Footer choices (mirrors ChromeAppearanceCss). */
export function footerColours(f: RecipeFooterAppearance | null | undefined, p: ChromePalette): FooterColours {
  const dark = scheme(p, "dark");
  const v = f ?? {};
  const page = scheme(p, "page");
  const onPage = v.background === "transparent" || v.background === "inherit";
  const footer = onPage ? page?.background ?? "#FFFFFF" : surfaceColour(p, v.background, dark?.background ?? "#0F172A");
  const base = onPage ? page?.foreground ?? "#0F172A" : surfaceText(p, v.background) ?? dark?.foreground ?? "#F8FAFC";
  const text = textColour(p, v.bodyText, base);
  const link = textColour(p, v.link, text);
  return {
    footer,
    text,
    heading: textColour(p, v.headingText, text),
    link,
    linkHover: textColour(p, v.linkHover, link),
    muted: textColour(p, v.mutedText, text),
    bottom: surfaceColour(p, v.bottomBarBackground, footer),
    bottomText: textColour(p, v.bottomBarText, surfaceText(p, v.bottomBarBackground) ?? text),
    newsletter: surfaceColour(p, v.newsletterBackground, "transparent"),
    newsletterText: surfaceText(p, v.newsletterBackground) ?? text,
  };
}

const region = <T extends string>(id: T, active: T, label: string, onPick: (r: T) => void, body: TemplateResult, cls: string, style = "") =>
  html`<button type="button" class="cm-region ${cls}" style=${style} aria-pressed=${id === active ? "true" : "false"}
    aria-label=${label} title=${label} @click=${() => onPick(id)}>${body}</button>`;

/** The header mock: bar with logo, links and a button, an open dropdown, and the bar when scrolled. */
export function headerMock(c: HeaderColours, active: HeaderRegion, onPick: (r: HeaderRegion) => void, button: TemplateResult): TemplateResult {
  const bar = c.bar === "transparent" ? "repeating-conic-gradient(#e4e4e7 0% 25%, #fff 0% 50%) 50% / 14px 14px" : c.bar;
  return html`<div class="cm cm-header" role="group" aria-label="Header preview: pick a part to change it">
    <div class="cm-stack">
      ${region("bar", active, "Bar background and logo", onPick, html`
        <span class="cm-logo" style=${`filter:${c.logoFilter}`}><span></span></span>`, "cm-bar", `background:${bar};color:${c.barText}`)}
      <div class="cm-links">
        ${region("links", active, "Links: normal, hover and active", onPick, html`
          <span style=${`color:${c.active}`} class="cm-active">Home</span>
          <span style=${`color:${c.link}`}>About</span>
          <span style=${`color:${c.hover}`} class="cm-hover">Services ▾</span>`, "cm-linkset")}
        ${region("button", active, "Header button", onPick, button, "cm-button")}
      </div>
      ${region("dropdown", active, "Dropdown menu", onPick, html`
        <span style=${`color:${c.dropdownText}`}>Design</span>
        <span style=${`color:${c.dropdownText}`}>Build</span>`, "cm-dropdown", `background:${c.dropdown}`)}
    </div>
    ${region("sticky", active, "When scrolled (sticky bar)", onPick, html`
      <span class="cm-caption">When scrolled</span>
      <span class="cm-logo cm-logo--small" style=${`filter:${c.logoFilter}`}><span></span></span>
      <span style=${`color:${c.stickyText}`}>Home</span><span style=${`color:${c.stickyText}`}>About</span>`,
      "cm-sticky", `background:${c.sticky}`)}
  </div>`;
}

/** The footer mock: columns with heading, text and links, a newsletter box and the bottom bar. */
export function footerMock(c: FooterColours, active: FooterRegion, onPick: (r: FooterRegion) => void, button: TemplateResult): TemplateResult {
  return html`<div class="cm cm-footer" role="group" aria-label="Footer preview: pick a part to change it">
    <div class="cm-stack cm-footer-body">
      ${region("footer", active, "Footer background", onPick, html`<span class="cm-caption">Footer</span>`, "cm-footer-bg", `background:${c.footer};color:${c.text}`)}
      <div class="cm-footer-cols">
        ${region("text", active, "Headings, text and muted text", onPick, html`
          <strong style=${`color:${c.heading}`}>COMPANY</strong>
          <span style=${`color:${c.text}`}>12 High Street</span>
          <span style=${`color:${c.muted};opacity:.8`}>Open Mon–Fri</span>`, "cm-col")}
        ${region("links", active, "Links and link hover", onPick, html`
          <span style=${`color:${c.link}`}>Services</span>
          <span style=${`color:${c.linkHover}`} class="cm-hover">Contact</span>`, "cm-col")}
        ${region("newsletter", active, "Newsletter box and button", onPick, html`
          <span class="cm-input"></span>${button}`, "cm-newsletter",
          `background:${c.newsletter};color:${c.newsletterText}${c.newsletter === "transparent" ? ";outline:1px dashed color-mix(in srgb, currentColor 35%, transparent)" : ""}`)}
      </div>
    </div>
    ${region("bottom", active, "Bottom bar", onPick, html`<span style=${`color:${c.bottomText}`}>© 2026 Your company</span>
      <span style=${`color:${c.bottomText}`}>Privacy</span>`, "cm-bottom", `background:${c.bottom}`)}
  </div>`;
}

export const chromePreviewStyles = css`
  .cm { display: grid; gap: 6px; margin-bottom: 12px; font-size: 11px; }
  .cm-stack { position: relative; display: grid; }
  .cm-region { font: inherit; cursor: pointer; border: 1px solid transparent; border-radius: 6px; padding: 0; background: none; color: inherit; text-align: left; }
  .cm-region:hover { outline: 1px dashed var(--uui-color-border-emphasis); outline-offset: 1px; }
  .cm-region[aria-pressed="true"] { outline: 2px solid var(--uui-color-selected); outline-offset: 1px; }
  .cm-region:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
  .cm-bar { grid-area: 1 / 1; height: 46px; display: flex; align-items: center; padding: 0 10px; border: 1px solid var(--uui-color-border); }
  .cm-logo { display: inline-flex; gap: 3px; align-items: center; }
  .cm-logo span { width: 34px; height: 12px; border-radius: 3px; background: linear-gradient(90deg, #2563eb, #0f172a); }
  .cm-logo--small span { width: 22px; height: 8px; }
  .cm-links { grid-area: 1 / 1; align-self: start; justify-self: end; display: flex; align-items: center; gap: 8px; height: 46px; padding-right: 8px; pointer-events: none; }
  .cm-links .cm-region { pointer-events: auto; }
  .cm-linkset { display: flex; gap: 10px; padding: 4px 6px; font-weight: 600; }
  .cm-active { text-decoration: underline; text-underline-offset: 3px; }
  .cm-hover { text-decoration: underline dotted; }
  .cm-button { padding: 2px; }
  .cm-dropdown {
    grid-area: 2 / 1; justify-self: end; margin: -2px 92px 0 0; width: 92px; display: grid; gap: 4px; padding: 7px 9px;
    box-shadow: 0 6px 16px rgba(15,23,42,.14); border: 1px solid var(--uui-color-border);
  }
  .cm-sticky { display: flex; align-items: center; gap: 10px; height: 30px; padding: 0 10px; border: 1px solid var(--uui-color-border); font-weight: 600; }
  .cm-caption { font-size: 9.5px; text-transform: uppercase; letter-spacing: .06em; opacity: .7; font-weight: 700; }
  .cm-sticky .cm-caption { color: var(--uui-color-text-alt); opacity: 1; margin-right: auto; order: 9; }
  .cm-footer-body { min-height: 108px; }
  .cm-footer-bg { grid-area: 1 / 1; padding: 6px 10px; align-items: flex-start; display: flex; border: 1px solid var(--uui-color-border); }
  .cm-footer-cols { grid-area: 1 / 1; display: grid; grid-template-columns: 1fr 1fr 1.3fr; gap: 8px; padding: 24px 10px 10px; pointer-events: none; }
  .cm-footer-cols .cm-region { pointer-events: auto; }
  .cm-col { display: grid; gap: 3px; align-content: start; padding: 3px 5px; }
  .cm-newsletter { display: grid; gap: 5px; align-content: start; padding: 7px; }
  .cm-input { height: 14px; border-radius: 3px; background: color-mix(in srgb, currentColor 18%, transparent); }
  .cm-bottom { display: flex; justify-content: space-between; padding: 7px 10px; border: 1px solid var(--uui-color-border); }
  .cm-btn { display: inline-flex; align-items: center; padding: 4px 9px; font-size: 10.5px; font-weight: 600; border: 1px solid transparent; white-space: nowrap; }
`;
