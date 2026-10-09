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
  type TrackingSettingsValue,
} from "../shared/contracts.js";
import {
  formatParamLines,
  normalizeValue,
  parseParamLines,
  withSchemaVersion,
} from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";

const DEFAULT: TrackingSettingsValue = {
  schemaVersion: SCHEMA_VERSION,
  enabled: false,
};

@customElement("umbfy-sk-tracking-settings")
export class UmbfySkTrackingSettingsElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(
      normalizeValue<TrackingSettingsValue>(raw, DEFAULT),
    );
    this._paramsText = formatParamLines(this._value.eventParameters);
  }

  public get value(): TrackingSettingsValue {
    return this._value;
  }

  @state()
  private _value: TrackingSettingsValue = { ...DEFAULT };

  @state()
  private _paramsText = "";

  #commit(next: TrackingSettingsValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label">Tracking settings</span>
          <span class="sk-help"
            >Configure interaction tracking metadata. Values are stored as
            configuration only.</span
          >
        </div>

        <label class="sk-radio">
          <input
            type="checkbox"
            .checked=${this._value.enabled}
            aria-label="Enable tracking"
            @change=${(e: Event) =>
              this.#commit({
                ...this._value,
                enabled: (e.target as HTMLInputElement).checked,
              })}
          />
          Enable tracking
        </label>

        <div class="sk-field">
          <label for="sk-track-event">Event name</label>
          <input
            id="sk-track-event"
            class="sk-input"
            type="text"
            .value=${this._value.eventName ?? ""}
            ?disabled=${!this._value.enabled}
            @change=${(e: Event) =>
              this.#commit({
                ...this._value,
                eventName: (e.target as HTMLInputElement).value || undefined,
              })}
          />
        </div>

        <div class="sk-field">
          <label for="sk-track-params"
            >Event parameters (key=value, one per line)</label
          >
          <textarea
            id="sk-track-params"
            class="sk-textarea"
            rows="4"
            .value=${this._paramsText}
            ?disabled=${!this._value.enabled}
            @change=${(e: Event) => {
              this._paramsText = (e.target as HTMLTextAreaElement).value;
              this.#commit({
                ...this._value,
                eventParameters: parseParamLines(this._paramsText),
              });
            }}
          ></textarea>
        </div>

        <div class="sk-field">
          <label for="sk-track-consent">Consent category</label>
          <input
            id="sk-track-consent"
            class="sk-input"
            type="text"
            .value=${this._value.consentCategory ?? ""}
            ?disabled=${!this._value.enabled}
            @change=${(e: Event) =>
              this.#commit({
                ...this._value,
                consentCategory:
                  (e.target as HTMLInputElement).value || undefined,
              })}
          />
        </div>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Summary</div>
          ${this._value.enabled
            ? html`<span
                >${this._value.eventName || "(unnamed event)"} ·
                ${Object.keys(this._value.eventParameters ?? {}).length}
                params</span
              >`
            : html`<span>Tracking disabled</span>`}
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkTrackingSettingsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-tracking-settings": UmbfySkTrackingSettingsElement;
  }
}
