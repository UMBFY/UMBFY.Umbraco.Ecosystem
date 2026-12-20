import { customElement, property } from "@umbraco-cms/backoffice/external/lit";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { UmbfyDesignPickerBase } from "./design-picker.element.js";
import type { DesignSourceKind } from "../shared/design-options.js";

/**
 * UMBFY Design Picker (V1 issue #434) on a field that stores the id as plain text: by default the theme's
 * button styles, and with the data type's `source` setting any of its other registries (bands, fonts,
 * schemes). Everything but the storage shape lives in {@link UmbfyDesignPickerBase}.
 */
@customElement("umbfy-sk-style-id-picker")
export class UmbfySkStyleIdPickerElement extends UmbfyDesignPickerBase {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._selected = typeof raw === "string" ? raw.trim() : "";
  }

  public get value(): string | undefined {
    return this._selected.length ? this._selected : undefined;
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this.readConfig(config);
  }

  protected override get defaultSource(): DesignSourceKind {
    return "buttons";
  }
}

export default UmbfySkStyleIdPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-style-id-picker": UmbfySkStyleIdPickerElement;
  }
}
