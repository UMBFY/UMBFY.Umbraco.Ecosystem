import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { consumeDesignPalette } from "../shared/design-palette.js";
import { controlStyles, optionGrid, type VisualOption } from "../shared/visual-controls.js";
import { BUILT_IN_BUTTON_STYLES, buttonPreviewStyle } from "../shared/buttons.js";
import {
  isMissingStyle,
  stylePickerSummary,
  styleRegistryKind,
  themeStyleOptions,
  type StylePickerOption,
  type StyleRegistryKind,
} from "../shared/style-picker.js";
import { BUTTON_DEFAULT_ID } from "../shared/theme-designer.js";
import type { DesignButtonStyle, DesignPalette, DesignScheme, DesignSectionStyle } from "../api/design.api.js";
import { sectionPreview, sectionPreviewStyles } from "../shared/section-preview.js";

const RADIUS: Record<string, string> = { square: "0", small: "3px", rounded: "6px", large: "10px" };

function schemeOf(schemes: DesignScheme[], id: string | null | undefined): DesignScheme | undefined {
  return id ? schemes.find((s) => s.id === id) : undefined;
}

/** A small band drawn with the style's own colours and frame. */
function bandPreview(style: DesignSectionStyle, schemes: DesignScheme[]): string {
  const own = schemeOf(schemes, style.scheme);
  const from = schemeOf(schemes, style.gradientFrom);
  const to = schemeOf(schemes, style.gradientTo);
  const page = schemeOf(schemes, "page");
  const background =
    from && to
      ? `linear-gradient(${style.gradientAngle ?? 135}deg, ${from.background}, ${to.background})`
      : (own?.background ?? page?.background ?? "var(--uui-color-surface)");
  const parts = [
    `background:${background}`,
    `color:${own?.foreground ?? from?.foreground ?? page?.foreground ?? "inherit"}`,
    `border-radius:${RADIUS[style.radius ?? "rounded"] ?? RADIUS.rounded}`,
    `border:${style.border && style.border !== "none" ? `1px solid ${own?.border ?? "currentColor"}` : "1px solid transparent"}`,
  ];
  return parts.join(";");
}

/**
 * UMBFY Style Id Picker (V1 issue #434): a native theme field that names one of the theme's own styles — the
 * Base Button, a built-in variant or a style the theme defined — stored as its stable id.
 *
 * The options come from the scoped design API for the document being edited (a theme node resolves to itself),
 * so the tiles show what the style actually looks like in this theme rather than a word. A stored id the theme
 * no longer defines is kept and reported, never silently dropped: the editor sees it is missing and the value
 * survives save and reload until they change it.
 */
@customElement("umbfy-sk-style-id-picker")
export class UmbfySkStyleIdPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._selected = typeof raw === "string" ? raw.trim() : "";
  }

  public get value(): string | undefined {
    return this._selected.length ? this._selected : undefined;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._registry = styleRegistryKind(config?.getValueByAlias<string>("registry"));
  }

  @state() private _selected = "";
  @state() private _registry: StyleRegistryKind = "buttons";
  @state() private _palette?: DesignPalette;
  @state() private _loaded = false;

  constructor() {
    super();
    consumeDesignPalette(this, (palette) => {
      this._palette = palette;
      this._loaded = true;
    });
  }

  #choose(id: string | null): void {
    if (this.readonly) return;
    this._selected = id ?? "";
    this.dispatchEvent(new UmbChangeEvent());
  }

  /** The styles the theme offers, as the picker lists them. */
  #styles(): StylePickerOption[] {
    return themeStyleOptions(this._registry, this._palette, BUILT_IN_BUTTON_STYLES, BUTTON_DEFAULT_ID);
  }

  #options(): VisualOption[] {
    const schemes = this._palette?.schemes ?? [];
    if (this._registry === "fonts") {
      // Each face drawn in itself, at the style and weight the library entry names, so the row is picked by
      // sight. The family is already loaded by the page's own theme CSS when the theme is in use.
      return (this._palette?.fonts ?? []).map((font) => ({
        value: font.id,
        label: font.name,
        ariaLabel: `${font.name} font`,
        visual: html`<span
          class="sk-font-preview"
          style=${`font-family:${font.stack};font-style:${font.style};font-weight:${font.weight}`}
          >Aa</span
        >`,
      }));
    }

    if (this._registry === "sections") {
      return (this._palette?.sectionStyles ?? []).map((style) => ({
        value: style.id,
        label: style.name,
        ariaLabel: `${style.name} band style`,
        visual: html`<span class="sk-band" style=${bandPreview(style, schemes)}>Aa</span>`,
      }));
    }

    const buttons: DesignButtonStyle[] = this._palette?.buttonStyles?.length
      ? this._palette.buttonStyles
      : BUILT_IN_BUTTON_STYLES;
    return buttons.map((style) => ({
      value: style.id,
      label: style.name,
      ariaLabel: `${style.name} button style`,
      visual: html`<span class="sk-btn-preview" style=${buttonPreviewStyle(style, schemes, "small")}>Button</span>`,
    }));
  }

  override render() {
    const options = this.#options();
    const styles = this.#styles();
    const schemes = this._palette?.schemes ?? [];
    const missing = isMissingStyle(this._selected, styles, this._loaded);
    const label =
      this._registry === "sections" ? "Band style" : this._registry === "fonts" ? "Font" : "Button style";

    return html`<div class="sk-style-id">
      ${optionGrid({
        label,
        hideLabel: true,
        value: this._selected.length ? this._selected : null,
        options,
        inherit: { label: "Default", detail: "Follows the theme" },
        layout: "tiles",
        onChange: (id) => this.#choose(id),
      })}
      ${this._registry === "sections"
        ? sectionPreview(
            (this._palette?.sectionStyles ?? []).find((style) => style.id === this._selected) ??
              (this._palette?.sectionStyles ?? []).find((style) => style.isDefault),
            schemes,
          )
        : nothing}
      ${this._registry === "fonts" && this._loaded && (this._palette?.fonts?.length ?? 0) === 0
        ? html`<p class="sk-missing" role="status">
            This theme's Font Library is empty. Add a font to it on the theme's Fonts tab, then pick it here.
          </p>`
        : nothing}
      ${missing
        ? html`<p class="sk-missing" role="status">
            <strong>${stylePickerSummary("preset", this._selected, styles)}</strong> — this theme no longer defines
            it. The value is kept until you choose another, so nothing is lost by saving.
          </p>`
        : nothing}
      ${this._loaded && !this._palette
        ? html`<p class="sk-missing" role="status">
            This theme's styles could not be loaded, so only the stored value is shown.
          </p>`
        : nothing}
    </div>`;
  }

  static override styles = [
    controlStyles,
    sectionPreviewStyles,
    css`
      :host { display: block; }
      .sk-style-id .vc-options--tiles { grid-template-columns: repeat(auto-fill, minmax(104px, 1fr)); gap: 8px; }
      .sk-style-id .vc-option { padding: 10px 8px 9px; gap: 6px; }
      .sk-btn-preview {
        display: inline-flex; align-items: center; justify-content: center;
        min-width: 64px; font-size: 10px; line-height: 1; white-space: nowrap;
      }
      .sk-font-preview {
        display: inline-flex; align-items: center; justify-content: center;
        width: 100%; min-height: 28px; font-size: 20px; line-height: 1;
      }
      .sk-band {
        display: flex; align-items: center; justify-content: center;
        width: 100%; min-height: 26px; font-size: 10px; font-weight: 700;
      }
      .sk-missing {
        margin: 8px 0 0; padding: 6px 8px; font-size: 11px; line-height: 1.35;
        border-radius: 4px; border-left: 3px solid var(--uui-color-warning-standalone, #f5c1bc);
        background: var(--uui-color-warning, #fdf2f0); color: var(--uui-color-text);
      }
    `,
  ];
}

export default UmbfySkStyleIdPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-style-id-picker": UmbfySkStyleIdPickerElement;
  }
}
