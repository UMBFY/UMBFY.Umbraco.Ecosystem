import { css, html, customElement, property, state, unsafeCSS } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { dropdownFlexibleValue, readConfigItems, readDropdownLabel } from "../shared/dropdown-flexible.js";
import { controlStyles, optionGrid } from "../shared/visual-controls.js";
import {
  selectedVisual,
  visualChoiceDrawingStyles,
  visualChoiceSet,
  visualOptions,
  type VisualChoiceSet,
} from "../shared/visual-choices.js";

/** Tiles with a small drawing per choice; subclasses decide how the choice is stored. */
export abstract class UmbfyVisualChoiceBase extends UmbLitElement {
  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() protected _set?: VisualChoiceSet;
  @state() protected _items: string[] = [];
  @state() protected _selected?: string;

  protected abstract emit(): void;

  #choose(value: string | null): void {
    if (this.readonly) return;
    this._selected = value ?? undefined;
    this.emit();
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    const options = visualOptions(this._set, this._items);
    return html`<fieldset class="vch" ?disabled=${this.readonly}>
      ${optionGrid({
        label: this._set?.label ?? "Options",
        hideLabel: true,
        value: selectedVisual(this._set, this._selected),
        options,
        inherit: this._set?.inherit ?? { label: "Default", detail: "Not set" },
        layout: "tiles",
        onChange: (value) => this.#choose(value),
      })}
    </fieldset>`;
  }

  static override styles = [
    controlStyles,
    css`
      :host { display: block; }
      .vch { border: 0; margin: 0; padding: 0; min-width: 0; }
      .vch .vc-field { margin-bottom: 0; }
      .vch .vc-options--tiles { grid-template-columns: repeat(auto-fill, minmax(96px, 1fr)); gap: 8px; }
      .vch .vc-option { padding: 10px 8px 9px; gap: 6px; justify-content: flex-start; }
      .vch .vc-option-help { font-size: 10.5px; line-height: 1.25; }
      ${unsafeCSS(visualChoiceDrawingStyles)}
    `,
  ];
}

/**
 * UMBFY Visual Choice (0.76) for Umbraco DropDown.Flexible: card type, image position, image shape, card width and
 * height as pictures. Stores the same string[] Umbraco's drop-down stores, so a data type can switch to it (and
 * back) without touching content. The picture set comes from the data type's `visual` setting, else from its items.
 */
@customElement("umbfy-sk-visual-choice")
export class UmbfySkVisualChoiceElement extends UmbfyVisualChoiceBase {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._selected = readDropdownLabel(raw);
  }

  public get value(): string[] | undefined {
    return dropdownFlexibleValue(this._selected);
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._items = readConfigItems(config);
    this._set = visualChoiceSet(config?.getValueByAlias<string>("visual") ?? undefined, this._items);
  }

  protected emit(): void {
    // The value getter reads _selected; nothing else to keep.
  }
}

export default UmbfySkVisualChoiceElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-visual-choice": UmbfySkVisualChoiceElement;
  }
}
