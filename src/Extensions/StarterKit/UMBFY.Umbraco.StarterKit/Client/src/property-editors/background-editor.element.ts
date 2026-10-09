import {
  html,
  customElement,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "@umbraco-cms/backoffice/media";
import type { UmbInputMediaElement } from "@umbraco-cms/backoffice/media";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import {
  SCHEMA_VERSION,
  type BackgroundKind,
  type BackgroundStyleValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { COLOR_TOKEN_CATALOG } from "../shared/tokens.js";

const DEFAULT: BackgroundStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  mode: "inherit",
  kind: "inherit",
};

const KINDS: { id: BackgroundKind; label: string }[] = [
  { id: "inherit", label: "Default (from theme)" },
  { id: "transparent", label: "Transparent" },
  { id: "semantic", label: "Theme colour" },
  { id: "custom", label: "Custom colour" },
  { id: "media", label: "Image" },
];

const SURFACE_TOKENS = COLOR_TOKEN_CATALOG.filter(
  (t) => t.category === "surface" || t.category === "brand",
);

@customElement("umbfy-sk-background-editor")
export class UmbfySkBackgroundEditorElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(
      normalizeValue<BackgroundStyleValue>(raw, DEFAULT),
    );
  }

  public get value(): BackgroundStyleValue {
    return this._value;
  }

  @state()
  private _value: BackgroundStyleValue = { ...DEFAULT };

  #commit(next: BackgroundStyleValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #setKind(kind: BackgroundKind): void {
    const mode = kind === "inherit" ? "inherit" : kind === "custom" ? "custom" : "preset";
    this.#commit({
      ...this._value,
      schemaVersion: SCHEMA_VERSION,
      mode,
      kind,
    });
  }

  override render() {
    const kind = (this._value.kind ?? "inherit") as BackgroundKind;
    const previewBg =
      kind === "transparent"
        ? "transparent"
        : kind === "custom"
          ? this._value.customColor || "#e2e8f0"
          : kind === "semantic"
            ? SURFACE_TOKENS.find((t) => t.id === this._value.colorTokenId)
                ?.preview ?? "#f1f5f9"
            : kind === "media"
              ? "linear-gradient(135deg,#cbd5e1,#94a3b8)"
              : "var(--uui-color-surface)";

    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label">Background</span>
          <span class="sk-help"
            >Choose what sits behind this section: a theme colour (recommended),
            a custom colour, or an image.</span
          >
        </div>

        <div class="sk-field">
          <label for="sk-bg-kind">Kind</label>
          <select
            id="sk-bg-kind"
            class="sk-select"
            .value=${kind}
            @change=${(e: Event) =>
              this.#setKind((e.target as HTMLSelectElement).value as BackgroundKind)}
          >
            ${KINDS.map(
              (k) => html`<option value=${k.id}>${k.label}</option>`,
            )}
          </select>
        </div>

        ${kind === "semantic"
          ? html`
              <div class="sk-field">
                <label for="sk-bg-token">Color token</label>
                <select
                  id="sk-bg-token"
                  class="sk-select"
                  .value=${this._value.colorTokenId ?? ""}
                  @change=${(e: Event) =>
                    this.#commit({
                      ...this._value,
                      mode: "preset",
                      kind: "semantic",
                      colorTokenId: (e.target as HTMLSelectElement).value,
                    })}
                >
                  <option value="">Select token…</option>
                  ${SURFACE_TOKENS.map(
                    (t) =>
                      html`<option value=${t.id}>${t.label} (${t.id})</option>`,
                  )}
                </select>
              </div>
            `
          : null}

        ${kind === "custom"
          ? html`
              <div class="sk-field">
                <label for="sk-bg-custom">Custom color</label>
                <input
                  id="sk-bg-custom"
                  class="sk-input"
                  type="color"
                  .value=${this._value.customColor ?? "#2563eb"}
                  @input=${(e: Event) =>
                    this.#commit({
                      ...this._value,
                      mode: "custom",
                      kind: "custom",
                      customColor: (e.target as HTMLInputElement).value,
                    })}
                />
              </div>
            `
          : null}

        ${kind === "media"
          ? html`
              <div class="sk-field">
                <span class="sk-label">Background image</span>
                <umb-input-media
                  max="1"
                  .selection=${this._value.mediaKey ? [this._value.mediaKey] : []}
                  @change=${(e: Event) => {
                    const selection = (e.target as UmbInputMediaElement).selection ?? [];
                    this.#commit({
                      ...this._value,
                      mode: "preset",
                      kind: "media",
                      mediaKey: selection[0] || undefined,
                    });
                  }}
                ></umb-input-media>
                <span class="sk-help">Pick an image from the media library. Large photos work best; text sits on top.</span>
              </div>
              <div class="sk-field">
                <label for="sk-bg-fit">Fit</label>
                <select
                  id="sk-bg-fit"
                  class="sk-select"
                  .value=${this._value.fit ?? "cover"}
                  @change=${(e: Event) =>
                    this.#commit({
                      ...this._value,
                      fit: (e.target as HTMLSelectElement).value,
                    })}
                >
                  <option value="cover">Cover</option>
                  <option value="contain">Contain</option>
                  <option value="fill">Fill</option>
                </select>
              </div>
              <div class="sk-field">
                <label for="sk-bg-overlay"
                  >Overlay opacity
                  (${Math.round((this._value.overlayOpacity ?? 0) * 100)}%)</label
                >
                <input
                  id="sk-bg-overlay"
                  class="sk-input"
                  type="range"
                  min="0"
                  max="1"
                  step="0.05"
                  .value=${String(this._value.overlayOpacity ?? 0)}
                  @input=${(e: Event) =>
                    this.#commit({
                      ...this._value,
                      overlayOpacity: Number(
                        (e.target as HTMLInputElement).value,
                      ),
                    })}
                />
              </div>
            `
          : null}

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Preview · ${kind}</div>
          <div
            style="height:4rem;border-radius:var(--uui-border-radius);background:${previewBg};border:1px solid var(--uui-color-border)"
          ></div>
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkBackgroundEditorElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-background-editor": UmbfySkBackgroundEditorElement;
  }
}
