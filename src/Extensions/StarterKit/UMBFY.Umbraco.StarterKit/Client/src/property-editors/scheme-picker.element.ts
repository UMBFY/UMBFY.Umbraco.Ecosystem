import { customElement, property } from "@umbraco-cms/backoffice/external/lit";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { UmbfyDesignPickerBase } from "./design-picker.element.js";
import { dropdownFlexibleValue, readDropdownLabel } from "../shared/dropdown-flexible.js";
import type { DesignSourceKind } from "../shared/design-options.js";

/**
 * The same Design Picker on a field that stores what Umbraco's own drop-down stores, so a `DropDown.Flexible`
 * data type can move to it (and back) without touching content. Its default source is the theme's colour
 * schemes; the data type's `source` setting can point it at any other registry.
 */
@customElement("umbfy-sk-scheme-picker")
export class UmbfySkSchemePickerElement extends UmbfyDesignPickerBase {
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
  }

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
