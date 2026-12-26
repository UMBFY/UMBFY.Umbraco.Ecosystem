import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { UmbfyDesignPickerBase } from "./design-picker.element.js";
import { dropdownFlexibleValue, readDropdownLabel } from "../shared/dropdown-flexible.js";
import { optionGrid, swatchPicker } from "../shared/visual-controls.js";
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
        ${swatchPicker({
          label: "Base colour",
          value: base,
          inherit: { label: "Inherit", detail: "Follows the theme or base" },
          groups: [{ title: "Theme colours", kind: "scheme", swatches: schemes.map((scheme) => ({
            value: scheme.id, label: scheme.name, background: scheme.background, foreground: scheme.foreground,
          })) }],
          custom: true,
          onChange: (value) => this.#selectSurface(value),
        })}
        ${schemes.length === 0 ? html`
          <p class="vc-help" role="status">Theme colour previews are not available. You can still enter a custom colour or choose a scheme by name.</p>
          ${this._items.length ? optionGrid({
            label: "Theme colours",
            value: hex ? null : base,
            options: this._items.map((id) => ({ value: id, label: id })),
            onChange: (value) => this.#selectSurface(value),
          }) : nothing}
        ` : nothing}
        <label class="hex-label">
          <span class="vc-label">Custom colour (HEX)</span>
          <input class="vc-search" type="text" maxlength="7" placeholder="#2563EB"
            .value=${this._hexDraft ?? hex ?? ""}
            aria-invalid=${this._hexError ? "true" : "false"}
            @change=${(event: Event) => this.#editHex((event.target as HTMLInputElement).value)}
            @keydown=${(event: KeyboardEvent) => {
              if (event.key === "Enter") {
                event.preventDefault();
                this.#editHex((event.target as HTMLInputElement).value);
              }
            }} />
        </label>
        ${this._hexError ? html`<span class="vc-help" role="alert">Enter a HEX colour such as #2563EB or #ABC. The previous colour is unchanged.</span>` : nothing}
        ${shades.length ? html`
          <div class="shade-scale">${swatchPicker({
            label: "Shades",
            help: "500 is the base colour. Choose a lighter or darker shade.",
            groups: [{ kind: "colour", swatches: shades }],
            value: current,
            onChange: (value) => this.#selectSurface(value),
          })}</div>
          <p class="vc-help">Selected: <strong>${active?.background ?? background}</strong> ·
            ${hex ? "Custom colour is fixed" : "Follows theme colour changes"}</p>
        ` : base && schemes.length && !hex ? html`<p class="vc-help" role="status">This theme no longer defines the selected colour. Choose another colour or inherit; the saved value is kept until then.</p>` : nothing}
      </fieldset>
    `;
  }

  static override styles = [
    ...UmbfyDesignPickerBase.styles,
    css`
      .section-colours { min-width: 0; border: 0; margin: 0; padding: 0; display: grid; gap: 12px; }
      .hex-label { display: flex; flex-direction: column; gap: 4px; max-width: 240px; }
      .hex-label input[aria-invalid="true"] { border-color: var(--uui-color-danger); }
      .section-colours p { margin: 0; }
      .shade-scale .vc-swatches { grid-template-columns: repeat(auto-fill, minmax(44px, 1fr)); }
      .shade-scale .vc-swatch { padding: 5px 2px; }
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
