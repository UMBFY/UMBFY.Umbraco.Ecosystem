import {
  html,
  css,
  customElement,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { GRID_FIELDS, effectiveGrid, gridFieldsFromConfig, type GridDevice, type GridField } from "../shared/grid-layout.js";
import {
  SCHEMA_VERSION,
  type ResponsiveStyleValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";

const DEFAULT: ResponsiveStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  base: {},
  responsive: {},
};

type Device = "mobile" | "tablet" | "desktop";

const DEVICES: readonly { id: Device; label: string; hint: string; icon: string }[] = [
  { id: "mobile", label: "Phones", hint: "under 640px", icon: "icon-iphone" },
  { id: "tablet", label: "Tablets", hint: "640–1023px", icon: "icon-ipad" },
  { id: "desktop", label: "Desktops", hint: "1024px and wider", icon: "icon-display" },
];

/**
 * Visibility editor: show/hide a block per device, plus tighter spacing on phones.
 * Stores the existing ResponsiveStyleValue shape
 * (<c>responsive.{device}.visibility = "hidden"</c>, <c>responsive.mobile.padding</c>),
 * so values written by the previous free-text editor keep working.
 */
@customElement("umbfy-sk-responsive-editor")
export class UmbfySkResponsiveEditorElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(normalizeValue<ResponsiveStyleValue>(raw, DEFAULT));
  }

  public get value(): ResponsiveStyleValue {
    return this._value;
  }

  /** SK-08.12: data type configuration `fields` ("columns,gap,align") turns this into the Grid Layout editor. */
  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._gridFields = gridFieldsFromConfig(config?.getValueByAlias<unknown>("fields"));
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state()
  private _value: ResponsiveStyleValue = { ...DEFAULT };

  @state()
  private _gridFields: GridField[] = [];

  #setGrid(device: GridDevice, key: GridField, val: string): void {
    if (this.readonly) return;
    if (device === "desktop") {
      const base = { ...(this._value.base ?? {}) };
      if (val) base[key] = val;
      else delete base[key];
      this._value = withSchemaVersion({ ...this._value, base, responsive: this._value.responsive ?? {} });
      this.dispatchEvent(new UmbChangeEvent());
      return;
    }

    this.#set(device, key, val || undefined);
  }

  #renderGrid() {
    const rows: { id: GridDevice; label: string }[] = [
      { id: "desktop", label: "Desktop" },
      { id: "tablet", label: "Tablet" },
      { id: "mobile", label: "Phone" },
    ];
    const value = (device: GridDevice, key: GridField) =>
      device === "desktop" ? this._value.base?.[key] ?? "" : this._value.responsive?.[device]?.[key] ?? "";
    return html`
      <div class="sk-editor">
        <span class="sk-help">Empty cells follow the larger device; an empty desktop follows the block's Columns. An empty phone column count shows one column; an empty tablet one shows at most four.</span>
        <table class="grid">
          <thead>
            <tr><th scope="col">Device</th>${this._gridFields.map((f) => html`<th scope="col">${GRID_FIELDS[f].label}</th>`)}</tr>
          </thead>
          <tbody>
            ${rows.map(
              (row) => html`<tr>
                <th scope="row">${row.label}</th>
                ${this._gridFields.map(
                  (field) => html`<td>
                    <select class="sk-select" aria-label=${`${row.label} ${GRID_FIELDS[field].label}`} ?disabled=${this.readonly}
                      @change=${(e: Event) => this.#setGrid(row.id, field, (e.target as HTMLSelectElement).value)}>
                      <option value="">${row.id === "desktop" ? "Default" : "Same as above"}</option>
                      ${GRID_FIELDS[field].options.map(
                        ([v, label]) => html`<option value=${v} ?selected=${value(row.id, field) === v}>${label}</option>`,
                      )}
                    </select>
                  </td>`,
                )}
              </tr>`,
            )}
          </tbody>
        </table>
        <div class="grid-preview" aria-hidden="true">
          ${rows.map((row) => {
            const cols = Number(effectiveGrid(this._value, row.id, "columns") ?? (row.id === "desktop" ? 3 : 0)) || 0;
            return html`<div class="grid-preview__device">
              <span>${row.label}</span>
              <div class="grid-preview__cells" style="grid-template-columns:repeat(${cols || 1},1fr)">
                ${Array.from({ length: Math.max(cols, 1) * 2 }, () => html`<i></i>`)}
              </div>
              <small>${cols ? `${cols} per row` : "Automatic"}</small>
            </div>`;
          })}
        </div>
      </div>
    `;
  }

  #isVisible(device: Device): boolean {
    return this._value.responsive?.[device]?.visibility !== "hidden";
  }

  #set(device: Device, key: string, val: string | undefined): void {
    const responsive = { ...(this._value.responsive ?? {}) };
    const current = { ...(responsive[device] ?? {}) };
    if (val === undefined) {
      delete current[key];
    } else {
      current[key] = val;
    }

    if (Object.keys(current).length === 0) {
      delete responsive[device];
    } else {
      responsive[device] = current;
    }

    this._value = withSchemaVersion({ ...this._value, base: this._value.base ?? {}, responsive });
    this.dispatchEvent(new UmbChangeEvent());
  }

  #toggle(device: Device): void {
    this.#set(device, "visibility", this.#isVisible(device) ? "hidden" : undefined);
  }

  override render() {
    if (this._gridFields.length > 0) return this.#renderGrid();
    const hiddenEverywhere = DEVICES.every((d) => !this.#isVisible(d.id));
    const compactMobile = this._value.responsive?.mobile?.padding === "compact";

    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-help">Choose the devices this block appears on.</span>
        </div>

        <div class="devices" role="group" aria-label="Show on devices">
          ${DEVICES.map((device) => {
            const visible = this.#isVisible(device.id);
            return html`
              <button
                type="button"
                class="device ${visible ? "is-on" : "is-off"}"
                role="switch"
                aria-checked=${visible ? "true" : "false"}
                @click=${() => this.#toggle(device.id)}
              >
                <uui-icon name=${device.icon}></uui-icon>
                <span class="device__label">${device.label}</span>
                <span class="device__hint">${device.hint}</span>
                <span class="device__state">${visible ? "Shown" : "Hidden"}</span>
              </button>
            `;
          })}
        </div>

        ${hiddenEverywhere
          ? html`<div class="warning" role="status">
              This block is hidden on every device. Use “Hide This Block” under Advanced if you
              want to hide it temporarily.
            </div>`
          : null}

        <label class="compact">
          <input
            type="checkbox"
            .checked=${compactMobile}
            @change=${(e: Event) =>
              this.#set("mobile", "padding", (e.target as HTMLInputElement).checked ? "compact" : undefined)}
          />
          Use less vertical space on phones
        </label>
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .devices {
        display: grid;
        grid-template-columns: repeat(3, minmax(0, 1fr));
        gap: var(--uui-size-space-3);
      }
      .device {
        appearance: none;
        display: grid;
        justify-items: center;
        gap: var(--uui-size-space-1);
        padding: var(--uui-size-space-4) var(--uui-size-space-2);
        font: inherit;
        color: var(--uui-color-text);
        background: var(--uui-color-surface);
        border: 2px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        cursor: pointer;
      }
      .device uui-icon {
        font-size: 1.6rem;
      }
      .device.is-on {
        border-color: var(--uui-color-selected);
        background: var(--uui-color-surface-alt);
      }
      .device.is-off {
        opacity: 0.6;
        border-style: dashed;
      }
      .device:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 2px;
      }
      .device__label {
        font-weight: 600;
      }
      .device__hint,
      .device__state {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }
      .warning {
        padding: var(--uui-size-space-3);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-warning);
        color: var(--uui-color-warning-contrast);
      }
      .grid {
        border-collapse: collapse;
        width: 100%;
      }
      .grid th,
      .grid td {
        text-align: start;
        padding: var(--uui-size-space-1) var(--uui-size-space-2);
        border-bottom: 1px solid var(--uui-color-border);
      }
      .grid-preview {
        display: grid;
        grid-template-columns: repeat(3, minmax(0, 1fr));
        gap: var(--uui-size-space-3);
      }
      .grid-preview__device {
        display: grid;
        gap: var(--uui-size-space-1);
        font-size: var(--uui-type-small-size);
      }
      .grid-preview__cells {
        display: grid;
        gap: 3px;
      }
      .grid-preview__cells i {
        display: block;
        height: 0.9rem;
        border-radius: 2px;
        background: var(--uui-color-selected);
        opacity: 0.55;
      }
      .compact {
        display: flex;
        gap: var(--uui-size-space-2);
        align-items: center;
      }
    `,
  ];
}

export default UmbfySkResponsiveEditorElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-responsive-editor": UmbfySkResponsiveEditorElement;
  }
}
