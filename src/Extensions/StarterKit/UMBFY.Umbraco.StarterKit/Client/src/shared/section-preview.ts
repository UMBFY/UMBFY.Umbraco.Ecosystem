import { html, css, nothing, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import type { DesignScheme, DesignSectionStyle } from "../api/design.api.js";

/**
 * V1 issue #434: a live specimen of one band — heading, secondary heading, body with a link and highlighted
 * text, a blockquote and a small table — drawn in the band's own resolved colours. The server resolves every
 * colour to a real CSS value (`DesignStylePreview`), so the pane shows what the band will render as instead of
 * a token name; where a colour is not set the specimen inherits, exactly as the page will.
 */

/** The colours a band paints, as CSS custom properties on the specimen's root. */
function paint(style: DesignSectionStyle, schemes: DesignScheme[]): string {
  const p = style.preview;
  const own = schemes.find((s) => s.id === style.scheme);
  const page = schemes.find((s) => s.id === "page");

  const declarations: string[] = [
    `background:${p?.background ?? own?.background ?? page?.background ?? "transparent"}`,
    `color:${p?.text ?? own?.foreground ?? page?.foreground ?? "inherit"}`,
  ];

  const vars: [string, string | null | undefined][] = [
    ["--sk-heading", p?.heading],
    ["--sk-muted", p?.muted],
    ["--sk-eyebrow", p?.eyebrow],
    ["--sk-link", p?.link ?? own?.link ?? page?.link],
    ["--sk-border", p?.border ?? own?.border ?? page?.border],
    ["--sk-highlight", p?.highlight],
    ["--sk-highlight-text", p?.highlightText],
  ];

  for (const [name, value] of vars) {
    if (value) declarations.push(`${name}:${value}`);
  }

  return declarations.join(";");
}

/**
 * 0.105: the small drawing on a band style's tile: an eyebrow, a heading bar, two lines of text and a link,
 * each in the style's own resolved colours, so a style that only changes text colours no longer looks like
 * every other style on the same background. Inline styles only, because the tile lives in other elements'
 * shadow roots.
 */
export function bandTile(style: DesignSectionStyle | undefined, schemes: readonly DesignScheme[]): TemplateResult {
  const p = style?.preview;
  const own = schemes.find((s) => s.id === style?.scheme);
  const page = schemes.find((s) => s.id === "page");
  const text = p?.text ?? own?.foreground ?? page?.foreground ?? "#1f2937";
  const background = p?.background ?? own?.background ?? page?.background ?? "#ffffff";
  const bar = (color: string, width: string, height = "4px") =>
    html`<span style="display:block;height:${height};width:${width};border-radius:2px;background:${color}"></span>`;
  return html`<span
    aria-hidden="true"
    style="display:flex;flex-direction:column;gap:4px;padding:10px 12px;border-radius:6px;min-height:52px;box-sizing:border-box;background:${background};border:1px solid ${p?.border ?? own?.border ?? "rgba(0,0,0,.12)"}"
    >${bar(p?.eyebrow ?? p?.link ?? own?.link ?? text, "24%", "3px")}${bar(p?.heading ?? text, "58%", "6px")}${bar(
      text,
      "88%",
    )}${bar(p?.muted ?? text, "70%")}${bar(p?.link ?? own?.link ?? page?.link ?? text, "30%")}</span
  >`;
}

/** The specimen for one band. `label` names what is being previewed. */
export function sectionPreview(
  style: DesignSectionStyle | undefined,
  schemes: DesignScheme[],
  label?: string,
): TemplateResult | typeof nothing {
  if (!style) return nothing;

  return html`
    <div class="sk-band-preview" aria-live="polite">
      <div class="sk-band-preview__caption">Preview${label ? ` · ${label}` : ""}</div>
      <div class="sk-band-preview__band" style=${paint(style, schemes)}>
        <span class="sk-band-preview__eyebrow">Eyebrow</span>
        <h3>Heading</h3>
        <h4>Secondary heading</h4>
        <p>
          Body text with a <a href="#" @click=${(e: Event) => e.preventDefault()}>link</a> and some
          <mark>highlighted words</mark>.
        </p>
        <p class="sk-band-preview__muted">Muted copy, used for captions and secondary lines.</p>
        <blockquote>A short quotation, set the way this band sets quotations.</blockquote>
        <table>
          <tbody>
            <tr>
              <th scope="row">Row</th>
              <td>Cell</td>
            </tr>
            <tr>
              <th scope="row">Row</th>
              <td>Cell</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  `;
}

/** Styles the specimen needs; add to a host element's `styles`. */
export const sectionPreviewStyles = css`
  .sk-band-preview {
    margin-top: var(--uui-size-space-4, 12px);
  }

  .sk-band-preview__caption {
    font-size: 0.75rem;
    text-transform: uppercase;
    letter-spacing: 0.08em;
    opacity: 0.7;
    margin-bottom: 4px;
  }

  .sk-band-preview__band {
    padding: var(--uui-size-space-5, 18px);
    border: 1px solid var(--uui-color-divider-standalone, #d8d7d9);
    border-radius: 6px;
    display: grid;
    gap: 8px;
    font-size: 0.9rem;
  }

  .sk-band-preview__band > * {
    margin: 0;
  }

  .sk-band-preview__eyebrow {
    font-size: 0.7rem;
    text-transform: uppercase;
    letter-spacing: 0.1em;
    color: var(--sk-eyebrow, inherit);
  }

  .sk-band-preview__band :is(h3, h4) {
    color: var(--sk-heading, inherit);
    line-height: 1.2;
  }

  .sk-band-preview__band h3 {
    font-size: 1.25rem;
  }

  .sk-band-preview__band h4 {
    font-size: 1rem;
  }

  .sk-band-preview__muted {
    color: var(--sk-muted, inherit);
  }

  .sk-band-preview__band a {
    color: var(--sk-link, inherit);
  }

  .sk-band-preview__band mark {
    background: var(--sk-highlight, Mark);
    color: var(--sk-highlight-text, MarkText);
  }

  .sk-band-preview__band blockquote {
    border-inline-start: 3px solid var(--sk-border, currentColor);
    padding-inline-start: 10px;
    font-style: italic;
  }

  .sk-band-preview__band table {
    border-collapse: collapse;
    font-size: 0.85rem;
  }

  .sk-band-preview__band :is(th, td) {
    border: 1px solid var(--sk-border, currentColor);
    padding: 4px 8px;
    text-align: start;
  }
`;
