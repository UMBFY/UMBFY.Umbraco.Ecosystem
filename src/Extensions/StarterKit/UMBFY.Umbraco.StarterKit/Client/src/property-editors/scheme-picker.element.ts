import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { consumeDesignPalette, contrastLabel } from "../shared/design-palette.js";
import { controlStyles, optionGrid, type VisualOption } from "../shared/visual-controls.js";
import { dropdownFlexibleValue, readConfigItems, readDropdownLabel } from "../shared/dropdown-flexible.js";
import type { DesignPalette, DesignScheme } from "../api/design.api.js";

/** Title case for a scheme id the palette does not describe ("brand-dark" → "Brand dark"). */
function humanise(id: string): string {
  const words = id.replace(/[-_]+/g, " ").trim();
  return words.length ? words[0].toUpperCase() + words.slice(1) : id;
}

/**
 * UMBFY Scheme Picker (V1 issue #434): the colour scheme of a base button or a section style.
 *
 * It stores exactly what Umbraco's own drop-down stores, so the data type can move to it (and back) without
 * touching content. The difference is that an editor sees each scheme drawn in its own colours — the surface,
 * a heading, body text, a link and the border — rather than reading a list of ids. The schemes come from the
 * scoped design API for the document being edited, so they are this theme's, not a fixed set; when the API
 * cannot be reached the data type's own values are listed instead, so the field still works.
 */
@customElement("umbfy-sk-scheme-picker")
export class UmbfySkSchemePickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._selected = readDropdownLabel(raw) ?? "";
  }

  public get value(): string[] | undefined {
    return dropdownFlexibleValue(this._selected.length ? this._selected : undefined);
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._items = readConfigItems(config);
  }

  @state() private _selected = "";
  @state() private _items: string[] = [];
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

  /** The theme's own schemes, or the data type's values when the palette could not be loaded. */
  get #schemes(): DesignScheme[] {
    const live = this._palette?.schemes ?? [];
    if (live.length) return live;
    return this._items.map((id) => ({
      id,
      name: humanise(id),
      builtIn: true,
      background: "",
      foreground: "",
      muted: "",
      link: "",
      border: "",
      hover: "",
      checks: [],
    }));
  }

  #options(): VisualOption[] {
    return this.#schemes.map((scheme) => {
      const drawn = scheme.background.length > 0;
      const body = scheme.muted || scheme.foreground;
      return {
        value: scheme.id,
        label: scheme.name,
        ariaLabel: `${scheme.name} colour scheme`,
        help: this.#contrast(scheme),
        visual: drawn
          ? html`<span
              class="sk-scheme"
              style=${`background:${scheme.background};color:${scheme.foreground};border-color:${scheme.border || "transparent"}`}>
              <span class="sk-scheme__h" style=${`background:${scheme.foreground}`}></span>
              <span class="sk-scheme__t" style=${`background:${body}`}></span>
              <span class="sk-scheme__t sk-scheme__t--short" style=${`background:${body}`}></span>
              <span class="sk-scheme__a" style=${`background:${scheme.link || scheme.foreground}`}></span>
            </span>`
          : nothing,
      };
    });
  }

  /** The scheme's own body-on-surface check, so a low-contrast scheme is visible before it is chosen. */
  #contrast(scheme: DesignScheme): string | undefined {
    const check = scheme.checks?.find((c) => c.pair === "text") ?? scheme.checks?.[0];
    return check ? contrastLabel(check.ratio, check.required) : undefined;
  }

  override render() {
    return html`<div class="sk-scheme-picker">
      ${optionGrid({
        label: "Colour scheme",
        hideLabel: true,
        value: this._selected.length ? this._selected : null,
        options: this.#options(),
        inherit: { label: "Default", detail: "Follows the theme" },
        layout: "tiles",
        onChange: (id) => this.#choose(id),
      })}
      ${this._loaded && !this._palette
        ? html`<p class="sk-note" role="status">
            This theme's colours could not be loaded, so the schemes are listed by name only.
          </p>`
        : nothing}
    </div>`;
  }

  static override styles = [
    controlStyles,
    css`
      :host {
        display: block;
      }
      .sk-scheme-picker .vc-options--tiles {
        grid-template-columns: repeat(auto-fill, minmax(104px, 1fr));
        gap: 8px;
      }
      .sk-scheme {
        display: block;
        width: 100%;
        height: 44px;
        padding: 7px 8px;
        border-radius: 5px;
        border: 1px solid;
        box-sizing: border-box;
      }
      .sk-scheme__h,
      .sk-scheme__t,
      .sk-scheme__a {
        display: block;
        border-radius: 1.5px;
        opacity: 0.9;
      }
      .sk-scheme__h {
        width: 58%;
        height: 5px;
        margin-bottom: 5px;
      }
      .sk-scheme__t {
        width: 100%;
        height: 3px;
        margin-bottom: 4px;
        opacity: 0.6;
      }
      .sk-scheme__t--short {
        width: 72%;
      }
      .sk-scheme__a {
        width: 34%;
        height: 4px;
      }
      .sk-note {
        margin: var(--uui-size-space-2, 6px) 0 0;
        color: var(--uui-color-text-alt, #68676b);
        font-size: var(--uui-type-small-size, 12px);
      }
    `,
  ];
}

export default UmbfySkSchemePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-scheme-picker": UmbfySkSchemePickerElement;
  }
}
