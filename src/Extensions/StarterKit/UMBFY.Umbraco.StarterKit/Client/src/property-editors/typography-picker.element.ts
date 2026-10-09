import {
  html,
  customElement,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import {
  SCHEMA_VERSION,
  type TypographyStyleValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { TYPOGRAPHY_ROLES } from "../shared/tokens.js";

const DEFAULT: TypographyStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  mode: "inherit",
};

const ALIGNMENTS = ["start", "center", "end", "justify"] as const;

@customElement("umbfy-sk-typography-picker")
export class UmbfySkTypographyPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(
      normalizeValue<TypographyStyleValue>(raw, DEFAULT),
    );
  }

  public get value(): TypographyStyleValue {
    return this._value;
  }

  @state()
  private _value: TypographyStyleValue = { ...DEFAULT };

  #commit(next: TypographyStyleValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #inherit(): void {
    this.#commit({ schemaVersion: SCHEMA_VERSION, mode: "inherit" });
  }

  #onRole(e: Event): void {
    const roleId = (e.target as HTMLSelectElement).value;
    this.#commit({
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      roleId,
      alignment: this._value.alignment,
    });
  }

  #onAlign(e: Event): void {
    const alignment = (e.target as HTMLSelectElement).value;
    this.#commit({
      ...this._value,
      mode: this._value.mode === "inherit" ? "preset" : this._value.mode,
      alignment,
    });
  }

  override render() {
    const role =
      TYPOGRAPHY_ROLES.find((r) => r.id === this._value.roleId)?.label ??
      "Inherited";

    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label">Typography</span>
          <span class="sk-help"
            >Pick a typography role and optional text alignment.</span
          >
        </div>

        <div class="sk-toolbar">
          <button
            type="button"
            class="sk-btn"
            aria-pressed=${this._value.mode === "inherit" ? "true" : "false"}
            @click=${() => this.#inherit()}
          >
            Inherit
          </button>
        </div>

        <div class="sk-field">
          <label for="sk-type-role">Role</label>
          <select
            id="sk-type-role"
            class="sk-select"
            .value=${this._value.roleId ?? ""}
            @change=${(e: Event) => this.#onRole(e)}
          >
            <option value="">Select a role…</option>
            ${TYPOGRAPHY_ROLES.map(
              (r) => html`<option value=${r.id}>${r.label}</option>`,
            )}
          </select>
        </div>

        <div class="sk-field">
          <label for="sk-type-align">Alignment</label>
          <select
            id="sk-type-align"
            class="sk-select"
            .value=${this._value.alignment ?? "start"}
            @change=${(e: Event) => this.#onAlign(e)}
          >
            ${ALIGNMENTS.map(
              (a) => html`<option value=${a}>${a}</option>`,
            )}
          </select>
        </div>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Sample · ${role}</div>
          <p
            style="margin:0;text-align:${this._value.alignment ?? "start"};font-size:${this._value.roleId?.includes("display")
              ? "1.75rem"
              : this._value.roleId?.startsWith("type.h")
                ? "1.35rem"
                : "1rem"}"
          >
            The quick brown fox jumps over the lazy dog.
          </p>
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkTypographyPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-typography-picker": UmbfySkTypographyPickerElement;
  }
}
