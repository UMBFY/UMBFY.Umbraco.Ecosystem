import { html, css, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION, type SectionStyleValue } from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { consumeDesignPalette } from "../shared/design-palette.js";
import { sectionPreview, sectionPreviewStyles } from "../shared/section-preview.js";
import type { DesignPalette, DesignScheme, DesignSectionStyle } from "../api/design.api.js";

const DEFAULT: SectionStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };

const PADDING_LABELS: Record<string, string> = {
  none: "No space",
  compact: "Compact",
  comfortable: "Comfortable",
  spacious: "Spacious",
  extra: "Extra space",
};

const PADDING_PREVIEW: Record<string, string> = {
  none: "2px",
  compact: "6px",
  comfortable: "11px",
  spacious: "15px",
  extra: "19px",
};

const RADIUS_PREVIEW: Record<string, string> = { square: "0", small: "4px", rounded: "10px", large: "18px" };

const SHADOW_PREVIEW: Record<string, string> = {
  none: "none",
  soft: "0 1px 3px rgba(0,0,0,.14)",
  medium: "0 4px 10px rgba(0,0,0,.18)",
  strong: "0 10px 22px rgba(0,0,0,.26)",
};

/** What a style does, in the words an editor reads under its name. */
function describe(style: DesignSectionStyle): string {
  const parts: string[] = [];
  if (style.scheme) parts.push(style.scheme.replace(/-/g, " "));
  else if (style.gradientFrom && style.gradientTo) parts.push("gradient");
  if (style.padding) parts.push((PADDING_LABELS[style.padding] ?? style.padding).toLowerCase());
  if (style.radius && style.radius !== "square") parts.push(style.radius + " corners");
  if (style.shadow && style.shadow !== "none") parts.push(style.shadow + " shadow");
  if (style.border) parts.push("border");
  return parts.length ? parts.join(" · ") : "Plain band";
}

function scheme(schemes: DesignScheme[], id: string | null | undefined): DesignScheme | undefined {
  return id ? schemes.find((s) => s.id === id) : undefined;
}

/** Inline style of the band drawing: the style's own colours, space and frame. */
function bandStyle(style: DesignSectionStyle, schemes: DesignScheme[]): string {
  const own = scheme(schemes, style.scheme);
  const from = scheme(schemes, style.gradientFrom);
  const to = scheme(schemes, style.gradientTo);
  const page = scheme(schemes, "page");
  const declarations: string[] = [
    `padding-block:${PADDING_PREVIEW[style.padding ?? "comfortable"] ?? PADDING_PREVIEW.comfortable}`,
    `border-radius:${RADIUS_PREVIEW[style.radius ?? "square"] ?? "0"}`,
    `box-shadow:${SHADOW_PREVIEW[style.shadow ?? "none"] ?? "none"}`,
    `text-align:${style.align === "start" ? "left" : style.align === "end" ? "right" : "center"}`,
  ];

  if (from && to) {
    declarations.push(`background-image:linear-gradient(${style.gradientAngle ?? 135}deg,${from.background},${to.background})`);
    declarations.push(`color:${from.foreground}`);
  } else {
    declarations.push(`background-color:${own?.background ?? page?.background ?? "transparent"}`);
    declarations.push(`color:${own?.foreground ?? page?.foreground ?? "inherit"}`);
  }

  if (style.border) {
    declarations.push(`border:1px solid ${own?.border ?? page?.border ?? "currentColor"}`);
  }

  return declarations.join(";");
}

/**
 * UMBFY Section Style Picker (0.104, issue #433): the band styles the page's theme defines
 * (Theme, Sections tab). Empty keeps the theme's Base Content Section, so a block only ever stores an id
 * the theme owns — the look itself stays in one place.
 */
@customElement("umbfy-sk-section-style-picker")
export class UmbfySkSectionStylePickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(normalizeValue<SectionStyleValue>(raw, DEFAULT));
  }

  public get value(): SectionStyleValue {
    return this._value;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: SectionStyleValue = { ...DEFAULT };
  @state() private _palette?: DesignPalette;

  constructor() {
    super();
    consumeDesignPalette(this, (palette) => (this._palette = palette));
  }

  #choose(styleId: string): void {
    if (this.readonly) return;
    this._value = withSchemaVersion({ schemaVersion: SCHEMA_VERSION, mode: "preset", styleId });
    this.dispatchEvent(new UmbChangeEvent());
  }

  #reset(): void {
    if (this.readonly) return;
    this._value = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    const styles = this._palette?.sectionStyles ?? [];
    const schemes = this._palette?.schemes ?? [];
    const current = this._value.mode === "inherit" ? undefined : this._value.styleId;
    const named = styles.filter((s) => !s.isDefault);
    const base = styles.find((s) => s.isDefault);
    const unknown = current && !styles.some((s) => s.id === current);

    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${current ? styles.find((s) => s.id === current)?.name ?? "Unknown style" : base?.name ?? "Base Content Section"}</span>
          ${current ? html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#reset()}>Reset to base</button>` : nothing}
        </div>

        <p class="sk-help">
          Band styles come from this page's theme (Theme, Sections tab). Changing one there changes every block
          that uses it. A Background on this block still wins over the style's colours.
        </p>

        <div class="grid" role="listbox" aria-label="Section styles">
          <button type="button" role="option" class="card ${!current ? "is-selected" : ""}"
            aria-selected=${!current ? "true" : "false"} ?disabled=${this.readonly} @click=${() => this.#reset()}>
            <span class="band" aria-hidden="true" style=${base ? bandStyle(base, schemes) : ""}>Aa</span>
            <strong>${base?.name ?? "Base Content Section"}</strong>
            <span class="meta">${base ? describe(base) : "The theme's default band"}</span>
          </button>
          ${named.map((s) => {
            const selected = current === s.id;
            return html`<button type="button" role="option" class="card ${selected ? "is-selected" : ""}"
              aria-selected=${selected ? "true" : "false"} ?disabled=${this.readonly}
              @click=${() => this.#choose(s.id)}>
              <span class="band" aria-hidden="true" style=${bandStyle(s, schemes)}>Aa</span>
              <strong>${s.name}</strong>
              <span class="meta">${describe(s)}</span>
            </button>`;
          })}
        </div>

        ${sectionPreview(
          current ? styles.find((s) => s.id === current) : base,
          schemes,
          current ? styles.find((s) => s.id === current)?.name : base?.name,
        )}

        ${named.length === 0
          ? html`<p class="sk-help" role="status">
              This theme has only the base band. Add one on the theme's Sections tab to offer more here.
            </p>`
          : nothing}
        ${unknown
          ? html`<p class="sk-warning" role="status">
              The style saved on this block is not one of this theme's, so the block renders as the base band.
              Pick one above.
            </p>`
          : nothing}
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    sectionPreviewStyles,
    css`
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(9.5rem, 1fr));
        gap: var(--uui-size-space-3);
      }
      .card {
        display: flex;
        flex-direction: column;
        gap: 6px;
        align-items: stretch;
        text-align: left;
        padding: 10px;
        border: 1px solid var(--uui-color-border);
        border-radius: 10px;
        background: var(--uui-color-surface);
        color: inherit;
        cursor: pointer;
        font: inherit;
      }
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: inset 0 0 0 1px var(--uui-color-selected);
      }
      .card strong { font-size: 13px; }
      .meta { font-size: 11px; color: var(--uui-color-text-alt); text-transform: capitalize; }
      .band {
        display: block;
        font-size: 11px;
        line-height: 1;
        padding-inline: 8px;
        border: 0;
      }
    `,
  ];
}

export default UmbfySkSectionStylePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-section-style-picker": UmbfySkSectionStylePickerElement;
  }
}
