import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { UmbfyDesignPickerBase } from "./design-picker.element.js";
import { dropdownFlexibleValue, readDropdownLabel } from "../shared/dropdown-flexible.js";
import { optionGrid } from "../shared/visual-controls.js";
import { colourDots, colourFieldStyles, colourValueRow } from "../shared/colour-field.js";
import { sectionHex, sectionShadeSwatches, sectionShadeValue, sectionSurfaceSelection } from "../shared/section-surface-colours.js";
import type { DesignSourceKind } from "../shared/design-options.js";

/**
 * The same Design Picker on a field that stores what Umbraco's own drop-down stores, so a `DropDown.Flexible`
 * data type can move to it (and back) without touching content. Its default source is the theme's colour
 * schemes; the data type's `source` setting can point it at any other registry.
 */
@customElement("umbfy-sk-scheme-picker")
export class UmbfySkSchemePickerElement extends UmbfyDesignPickerBase {
  @state() private _sectionSurfaces = false;
  @state() private _hexDraft?: string;
  @state() private _hexError = false;

  @property({ attribute: false })
  public set value(raw: unknown) {
    this._selected = readDropdownLabel(raw) ?? "";
  }

  public get value(): string[] | undefined {
    return dropdownFlexibleValue(this._selected.length ? this._selected : undefined);
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this.readConfig(config);
    this._sectionSurfaces = config?.getValueByAlias<string>("visual") === "section-surface-colours";
  }

  #selectSurface(value: string | null): void {
    if (this.readonly) return;
    this._hexDraft = undefined;
    this._hexError = false;
    this.choose(value);
  }

  #editHex(raw: string): void {
    if (this.readonly) return;
    const trimmed = raw.trim();
    if (!trimmed) { this.#selectSurface(null); return; }
    const hex = sectionHex(trimmed.startsWith("#") ? trimmed : "#" + trimmed);
    if (hex) {
      this.#selectSurface(hex);
    } else {
      this._hexDraft = raw;
      this._hexError = true;
    }
  }

  override render() {
    if (!this._sectionSurfaces) return super.render();
    const selected = sectionSurfaceSelection(this._selected);
    const base = selected?.base ?? (this._selected || null);
    const hex = base ? sectionHex(base) : undefined;
    const schemes = this._palette?.schemes ?? [];
    const background = hex ?? schemes.find((scheme) => scheme.id === base)?.background;
    const current = selected ? sectionShadeValue(selected.base, selected.step) : this._selected;
    const shades = selected && background ? sectionShadeSwatches(selected.base, background) : [];
    const active = shades.find((shade) => shade.value === current);
    return html`
      <fieldset class="section-colours" ?disabled=${this.readonly}>
        ${colourValueRow({
          value: this._hexDraft ?? background ?? "",
          shown: background,
          label: "Base colour",
          readonly: this.readonly,
          placeholder: "Inherit from theme or enter HEX",
          invalid: this._hexError,
          clearable: Boolean(base || this._hexDraft),
          commitOnEnter: true,
          onPick: (value) => this.#selectSurface(sectionHex(value) ?? null),
          onText: (event) => this.#editHex((event.target as HTMLInputElement).value),
          onClear: () => this.#selectSurface(null),
        })}
        ${this._hexError ? html`<p class="note" role="alert">Enter a HEX colour such as #2563EB or #ABC. The previous colour is unchanged.</p>` : nothing}
        ${schemes.length ? html`<div class="suggestions">
          <span class="caption">Theme colours</span>
          ${colourDots(schemes.map((scheme) => ({
            value: scheme.id, colour: scheme.background, label: scheme.name,
          })), base, (value) => this.#selectSurface(value), this.readonly, "Theme colours")}
        </div>` : nothing}
        ${schemes.length === 0 ? html`
          <p class="vc-help" role="status">Theme colour previews are not available. You can still enter a custom colour or choose a scheme by name.</p>
          ${this._items.length ? optionGrid({
            label: "Theme colours",
            value: hex ? null : base,
            options: this._items.map((id) => ({ value: id, label: id })),
            onChange: (value) => this.#selectSurface(value),
          }) : nothing}
        ` : nothing}
        ${shades.length ? html`
          <div class="suggestions">
            <span class="caption">Shades · 500 is the base colour</span>
            ${colourDots(shades.map((shade) => ({
              value: shade.value, colour: shade.background, label: shade.label, description: shade.description,
            })), current, (value) => this.#selectSurface(value), this.readonly, "Shades", true)}
          </div>
          <p class="vc-help">Selected: <strong>${active?.background ?? background}</strong> ·
            ${hex ? "Custom colour is fixed" : "Follows theme colour changes"}</p>
        ` : base && schemes.length && !hex ? html`<p class="vc-help" role="status">This theme no longer defines the selected colour. Choose another colour or inherit; the saved value is kept until then.</p>` : nothing}
      </fieldset>
    `;
  }

  static override styles = [
    ...UmbfyDesignPickerBase.styles,
    colourFieldStyles,
    css`
      .section-colours { min-width: 0; border: 0; margin: 0; padding: 0; display: grid; gap: 8px; }
      .section-colours p, .section-colours .suggestions { margin: 0; }

    `,
  ];

  protected override get defaultSource(): DesignSourceKind {
    return "schemes";
  }
}

export default UmbfySkSchemePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-scheme-picker": UmbfySkSchemePickerElement;
  }
}
