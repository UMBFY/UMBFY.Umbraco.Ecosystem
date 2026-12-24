import { css, html, nothing, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import { typeLookStyle, type TypeLook } from "./style-library.js";

const SAMPLE: Record<string, string> = {
  "display-xl": "Big ideas, clearly told",
  "display-l": "Big ideas, clearly told",
  label: "Eyebrow label",
  button: "Button label",
  caption: "A caption under a photo or a table.",
  "body-small": "Small print and supporting text, a little quieter than the body.",
  body: "Body text reads like this: comfortable lines for paragraphs, lists and rich text.",
  "body-large": "A lead paragraph that introduces a section, a step larger than the body.",
};

const SCREENS: { key: keyof TypeLook["sizes"]; label: string }[] = [
  { key: "mobile", label: "Phone" },
  { key: "tablet", label: "Tablet" },
  { key: "desktop", label: "Desktop" },
  { key: "wide", label: "Wide" },
];

/** One role as the sidebar shows it: the text at desktop size, then its size on each screen. */
export function typeSpecimen(look: TypeLook, role: string, label: string, page: string): TemplateResult {
  const text = SAMPLE[role] ?? `${label}: the quick brown fox`;
  return html`<div class="type-specimen" style=${`background:${page}`}>
    <div class="type-main" style=${typeLookStyle(look, Math.min(look.sizes.desktop, 64))}>${text}</div>
    ${look.sizes.desktop > 64 ? html`<small class="type-note">Shown at 64px; ${look.sizes.desktop}px on a desktop.</small>` : nothing}
    <div class="type-screens">
      ${SCREENS.map(
        (s) => html`<figure>
          <span style=${typeLookStyle(look, Math.min(look.sizes[s.key], 40))}>Aa</span>
          <figcaption>${s.label} <strong>${look.sizes[s.key]}px</strong>${look.own[s.key] ? html` <em>set</em>` : nothing}</figcaption>
        </figure>`,
      )}
    </div>
  </div>`;
}

/** The base heading as every level renders it, largest first. */
export function headingLadder(rows: { role: string; label: string; look: TypeLook }[], page: string): TemplateResult {
  return html`<div class="type-specimen ladder" style=${`background:${page}`}>
    ${rows.map(
      (r) => html`<div class="rung">
        <small>${r.label} · ${r.look.sizes.desktop}px</small>
        <span style=${typeLookStyle(r.look, Math.min(r.look.sizes.desktop, 56))}>${r.label}: clear and readable</span>
      </div>`,
    )}
  </div>`;
}

export const typePreviewStyles = css`
  .type-specimen {
    border: 1px solid var(--uui-color-border);
    border-radius: 8px;
    padding: 20px 22px;
    display: grid;
    gap: 14px;
  }
  .type-main {
    overflow-wrap: anywhere;
  }
  .type-note {
    color: #64748b;
    font-size: 11px;
  }
  .type-screens {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    gap: 8px;
    border-top: 1px solid rgba(15, 23, 42, 0.1);
    padding-top: 12px;
  }
  .type-screens figure {
    margin: 0;
    display: grid;
    gap: 4px;
    align-content: end;
  }
  .type-screens figcaption {
    font: 11px/1.3 system-ui, sans-serif;
    color: #64748b;
    text-transform: none;
    letter-spacing: 0;
  }
  .type-screens em {
    font-style: normal;
    color: #15803d;
  }
  .ladder {
    gap: 10px;
  }
  .rung {
    display: grid;
    gap: 2px;
  }
  .rung small {
    font: 11px/1.2 system-ui, sans-serif;
    color: #64748b;
  }
  .rung span {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
`;
