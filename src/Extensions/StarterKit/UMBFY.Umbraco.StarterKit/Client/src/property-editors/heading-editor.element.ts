import { html, customElement, property, state, css } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { SCHEMA_VERSION } from "../shared/contracts.js";
import { editorStyles } from "../shared/styles.js";
import { elementsFromConfig } from "../shared/typography.js";

export interface HeadingValue {
  schemaVersion: string;
  text?: string;
  element?: string;
}

const DEFAULT: HeadingValue = { schemaVersion: SCHEMA_VERSION, text: "", element: "h2" };
const DEFAULT_ELEMENTS = ["h1", "h2", "h3", "h4", "h5", "h6", "p"];

/**
 * Heading editor (SK-08.14): title text plus the HTML element (h1–h6 or p) in one control,
 * so editors set meaning and wording together.
 */
@customElement("umbfy-sk-heading-editor")
export class UmbfySkHeadingEditorElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = normalize(raw);
  }

  public get value(): HeadingValue {
    return this._value;
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    const fromConfig = elementsFromConfig(config?.getValueByAlias<unknown>("elements"));
    this._elements = fromConfig.length ? fromConfig.filter((e) => e !== "span" && e !== "div") : [...DEFAULT_ELEMENTS];
    this._defaultElement = config?.getValueByAlias<string>("defaultElement") || this._elements[0] || "h2";
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: HeadingValue = { ...DEFAULT };
  @state() private _elements: string[] = [...DEFAULT_ELEMENTS];
  @state() private _defaultElement = "h2";

  #commit(patch: Partial<HeadingValue>): void {
    if (this.readonly) return;
    this._value = { ...this._value, ...patch, schemaVersion: SCHEMA_VERSION };
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    const element = this._value.element || this._defaultElement;
    return html`
      <div class="sk-editor">
        <div class="sk-row sk-heading-row">
          <div class="sk-field sk-heading-text">
            <label for="sk-heading-text">Title</label>
            <input
              id="sk-heading-text"
              class="sk-input"
              type="text"
              ?disabled=${this.readonly}
              .value=${this._value.text ?? ""}
              placeholder="Heading text"
              @input=${(e: Event) => this.#commit({ text: (e.target as HTMLInputElement).value })}
            />
          </div>
          <div class="sk-field">
            <span class="sk-label" id="sk-heading-el-label">Tag</span>
            <div class="sk-heading-tags" role="radiogroup" aria-labelledby="sk-heading-el-label">
              ${this._elements.map(
                (el) => html`<button
                  type="button"
                  class="sk-heading-tag"
                  role="radio"
                  aria-checked=${el === element ? "true" : "false"}
                  ?disabled=${this.readonly}
                  title=${el === "p" ? "Paragraph" : `Heading ${el.slice(1)}`}
                  @click=${() => this.#commit({ element: el })}
                >${el}</button>`,
              )}
            </div>
          </div>
        </div>
        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Preview · &lt;${element}&gt;</div>
          ${element === "p"
            ? html`<p class="sk-heading-preview" style="font-size:1.1rem;font-weight:500;margin:0">${this._value.text || "Heading text"}</p>`
            : html`<div class="sk-heading-preview" style=${`font-size:${sizeFor(element)};font-weight:700;margin:0;line-height:1.2`}>${this._value.text || "Heading text"}</div>`}
        </div>
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .sk-heading-row {
        align-items: end;
      }
      .sk-heading-text {
        flex: 1 1 12rem;
        min-width: 10rem;
      }
      .sk-input {
        width: 100%;
        box-sizing: border-box;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        font: inherit;
        background: var(--uui-color-surface);
        color: inherit;
      }
      .sk-heading-tags {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-1);
      }
      .sk-heading-tag {
        min-width: 2.25rem;
        padding: 0.35rem 0.5rem;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        font: inherit;
        font-size: var(--uui-type-small-size);
        font-weight: 600;
        text-transform: uppercase;
        cursor: pointer;
        color: inherit;
      }
      .sk-heading-tag[aria-checked="true"] {
        border-color: var(--uui-color-selected);
        box-shadow: 0 0 0 1px var(--uui-color-selected);
        background: color-mix(in srgb, var(--uui-color-selected) 12%, var(--uui-color-surface));
      }
    `,
  ];
}

function sizeFor(element: string): string {
  return ({ h1: "2rem", h2: "1.65rem", h3: "1.4rem", h4: "1.25rem", h5: "1.1rem", h6: "1rem" } as Record<string, string>)[element] ?? "1.25rem";
}

function normalize(raw: unknown): HeadingValue {
  if (typeof raw === "string") {
    // Legacy plain TextBox value.
    return { schemaVersion: SCHEMA_VERSION, text: raw, element: "h2" };
  }
  if (raw && typeof raw === "object") {
    const o = raw as HeadingValue;
    return {
      schemaVersion: SCHEMA_VERSION,
      text: typeof o.text === "string" ? o.text : "",
      element: typeof o.element === "string" && DEFAULT_ELEMENTS.includes(o.element) ? o.element : "h2",
    };
  }
  return { ...DEFAULT };
}

export default UmbfySkHeadingEditorElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-heading-editor": UmbfySkHeadingEditorElement;
  }
}
