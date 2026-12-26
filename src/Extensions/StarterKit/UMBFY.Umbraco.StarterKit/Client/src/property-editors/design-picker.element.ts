import { css, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { consumeDesignPalette } from "../shared/design-palette.js";
import { controlStyles, optionGrid } from "../shared/visual-controls.js";
import { readConfigItems } from "../shared/dropdown-flexible.js";
import {
  designEmptyNote,
  designOptions,
  designSourceKind,
  designSourceLabel,
  designStyleOptions,
  type DesignSourceKind,
} from "../shared/design-options.js";
import { isMissingStyle, stylePickerSummary } from "../shared/style-picker.js";
import { sectionPreview, sectionPreviewStyles } from "../shared/section-preview.js";
import type { DesignPalette } from "../api/design.api.js";

/**
 * UMBFY Design Picker (V1 issue #434): one picker for every native field that names something the theme itself
 * defines — a button style, a band style, a font, a colour scheme.
 *
 * The options come from the scoped design API for the document being edited (a theme node resolves to itself),
 * so the tiles show what each choice actually looks like in this theme rather than a word, and a registry the
 * theme grows shows up without a schema change. Which registry a field reads is the data type's `source`
 * setting (older data types say `registry`); the only thing a subclass decides is how the value is stored, so a
 * new storage shape or a new registry is added once.
 *
 * A stored id the theme no longer defines is kept and reported, never silently dropped: the editor sees it is
 * missing and the value survives save and reload until they change it.
 */
export abstract class UmbfyDesignPickerBase extends UmbLitElement {
  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() protected _selected = "";
  @state() protected _items: string[] = [];
  @state() protected _source: DesignSourceKind = "buttons";
  @state() protected _palette?: DesignPalette;
  @state() private _loaded = false;

  /** The registry this picker reads when the data type names none. */
  protected abstract get defaultSource(): DesignSourceKind;

  constructor() {
    super();
    consumeDesignPalette(this, (palette) => {
      this._palette = palette;
      this._loaded = true;
    });
  }

  protected readConfig(config: UmbPropertyEditorConfigCollection | undefined): void {
    this._items = readConfigItems(config);
    this._source = designSourceKind(
      config?.getValueByAlias<string>("source") ?? config?.getValueByAlias<string>("registry"),
      this.defaultSource,
    );
  }

  protected choose(id: string | null): void {
    if (this.readonly) return;
    this._selected = id ?? "";
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    const styles = designStyleOptions(this._source, this._palette, this._items);
    const missing = isMissingStyle(this._selected, styles, this._loaded);
    const note = designEmptyNote(this._source, this._palette, this._loaded);
    const schemes = this._palette?.schemes ?? [];

    return html`<div class="sk-design-picker">
      ${optionGrid({
        label: designSourceLabel(this._source),
        hideLabel: true,
        value: this._selected.length ? this._selected : null,
        options: designOptions(this._source, this._palette, this._items),
        inherit: { label: "Default", detail: "Follows the theme" },
        layout: "tiles",
        onChange: (id) => this.choose(id),
      })}
      ${this._source === "sections"
        ? sectionPreview(
            (this._palette?.sectionStyles ?? []).find((style) => style.id === this._selected) ??
              (this._palette?.sectionStyles ?? []).find((style) => style.isDefault),
            schemes,
          )
        : nothing}
      ${note ? html`<p class="sk-missing" role="status">${note}</p>` : nothing}
      ${missing
        ? html`<p class="sk-missing" role="status">
            <strong>${stylePickerSummary("preset", this._selected, styles)}</strong> — this theme no longer defines
            it. The value is kept until you choose another, so nothing is lost by saving.
          </p>`
        : nothing}
    </div>`;
  }

  static override styles = [
    controlStyles,
    sectionPreviewStyles,
    css`
      :host { display: block; }
      .sk-design-picker .vc-options--tiles { grid-template-columns: repeat(auto-fill, minmax(104px, 1fr)); gap: 8px; }
      .sk-design-picker .vc-option { padding: 10px 8px 9px; gap: 6px; }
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
      .sk-scheme {
        display: block; width: 100%; height: 44px; padding: 7px 8px;
        border-radius: 5px; border: 1px solid; box-sizing: border-box;
      }
      .sk-scheme__h,
      .sk-scheme__t,
      .sk-scheme__a { display: block; border-radius: 1.5px; opacity: .9; }
      .sk-scheme__h { width: 58%; height: 5px; margin-bottom: 5px; }
      .sk-scheme__t { width: 100%; height: 3px; margin-bottom: 4px; opacity: .6; }
      .sk-scheme__t--short { width: 72%; }
      .sk-scheme__a { width: 34%; height: 4px; }
      .sk-missing {
        margin: 8px 0 0; padding: 6px 8px; font-size: 11px; line-height: 1.35;
        border-radius: 4px; border-left: 3px solid var(--uui-color-warning-standalone, #f5c1bc);
        background: var(--uui-color-warning, #fdf2f0); color: var(--uui-color-text);
      }
    `,
  ];
}
