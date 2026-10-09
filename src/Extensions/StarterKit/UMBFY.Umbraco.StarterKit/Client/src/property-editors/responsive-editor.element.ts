import {
  html,
  css,
  customElement,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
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

  @state()
  private _value: ResponsiveStyleValue = { ...DEFAULT };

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
