import { customElement, property } from "@umbraco-cms/backoffice/external/lit";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { GRID_COLUMNS } from "../shared/visual-choices.js";
import { UmbfyVisualChoiceBase } from "./visual-choice.element.js";

/** Whole number from a raw property value (number or numeric text); undefined when empty or not a number. */
export function readColumns(raw: unknown): number | undefined {
  const n = typeof raw === "number" ? raw : typeof raw === "string" && raw.trim() ? Number(raw) : NaN;
  return Number.isInteger(n) ? n : undefined;
}

/**
 * UMBFY Columns Picker (0.76) for Umbraco.Integer: cards / features per row as pictures (1–6, or the data type's
 * min–max). Stores the number, so it replaces the number box without touching content.
 */
@customElement("umbfy-sk-columns-picker")
export class UmbfySkColumnsPickerElement extends UmbfyVisualChoiceBase {
  #value?: number;

  constructor() {
    super();
    this._set = GRID_COLUMNS;
    this._items = GRID_COLUMNS.options.map((o) => o.value);
  }

  @property({ attribute: false })
  public set value(raw: unknown) {
    this.#value = readColumns(raw);
    this._selected = this.#value === undefined ? undefined : String(this.#value);
  }

  public get value(): number | undefined {
    return this.#value;
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    const min = readColumns(config?.getValueByAlias<unknown>("min")) ?? 1;
    const max = readColumns(config?.getValueByAlias<unknown>("max")) ?? 6;
    this._items = GRID_COLUMNS.options.map((o) => o.value).filter((v) => Number(v) >= min && Number(v) <= max);
  }

  protected emit(): void {
    this.#value = readColumns(this._selected);
  }
}

export default UmbfySkColumnsPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-columns-picker": UmbfySkColumnsPickerElement;
  }
}
