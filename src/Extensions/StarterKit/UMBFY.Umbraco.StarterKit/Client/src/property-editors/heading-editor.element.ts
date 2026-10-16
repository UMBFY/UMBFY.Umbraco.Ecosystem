import { html, customElement, property, state, css, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { SCHEMA_VERSION } from "../shared/contracts.js";
import { editorStyles } from "../shared/styles.js";
import { elementsFromConfig } from "../shared/typography.js";

export type EyebrowPosition = "top" | "bottom";
export type EyebrowAlign = "start" | "center" | "end";
export type HeadingWeight = "s" | "m" | "l";
export type HeadingLine = "none" | "top" | "bottom" | "eyebrow-top" | "eyebrow-bottom";

export interface HeadingValue {
  schemaVersion: string;
  text?: string;
  element?: string;
  eyebrow?: string;
  eyebrowPosition?: EyebrowPosition;
  eyebrowAlign?: EyebrowAlign;
  weight?: HeadingWeight;
  line?: HeadingLine;
}

const DEFAULT: HeadingValue = {
  schemaVersion: SCHEMA_VERSION,
  text: "",
  element: "h2",
  eyebrow: "",
  eyebrowPosition: "top",
  eyebrowAlign: "start",
  weight: "m",
  line: "none",
};
const DEFAULT_ELEMENTS = ["h1", "h2", "h3", "h4", "h5", "h6", "p"];

/**
 * Heading editor: tag row on top, eyebrow + layout options, editable preview (title) with a small
 * “Preview · &lt;h5&gt;” caption — same density idea as the rich-text preview strip.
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
    const position = this._value.eyebrowPosition || "top";
    const align = this._value.eyebrowAlign || "start";
    const weight = this._value.weight || "m";
    const line = this._value.line || "none";
    const eyebrow = this._value.eyebrow ?? "";
    const title = this._value.text ?? "";

    const eyebrowBlock = html`
      <div class="sk-eyebrow-row" data-align=${align}>
        <input
          class="sk-eyebrow-input"
          type="text"
          ?disabled=${this.readonly}
          .value=${eyebrow}
          placeholder="Eyebrow (optional)"
          aria-label="Eyebrow"
          @input=${(e: Event) => this.#commit({ eyebrow: (e.target as HTMLInputElement).value })}
        />
      </div>
    `;

    return html`
      <div class="sk-editor sk-heading">
        <div class="sk-heading-tags" role="radiogroup" aria-label="Heading tag">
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

        <div class="sk-options" role="group" aria-label="Heading options">
          <div class="sk-opt">
            <span class="sk-opt-label">Eyebrow</span>
            <div class="sk-seg" role="radiogroup" aria-label="Eyebrow position">
              ${(["top", "bottom"] as const).map(
                (p) => html`<button
                  type="button"
                  role="radio"
                  aria-checked=${position === p ? "true" : "false"}
                  class="sk-seg-btn"
                  ?disabled=${this.readonly}
                  @click=${() => this.#commit({ eyebrowPosition: p })}
                >${p === "top" ? "Top" : "Bottom"}</button>`,
              )}
            </div>
            <div class="sk-seg" role="radiogroup" aria-label="Eyebrow align">
              ${([
                ["start", "Left"],
                ["center", "Center"],
                ["end", "Right"],
              ] as const).map(
                ([v, label]) => html`<button
                  type="button"
                  role="radio"
                  aria-checked=${align === v ? "true" : "false"}
                  class="sk-seg-btn"
                  ?disabled=${this.readonly}
                  title=${label}
                  @click=${() => this.#commit({ eyebrowAlign: v })}
                >${label[0]}</button>`,
              )}
            </div>
          </div>
          <div class="sk-opt">
            <span class="sk-opt-label">Weight</span>
            <div class="sk-seg" role="radiogroup" aria-label="Title weight">
              ${([
                ["s", "S"],
                ["m", "M"],
                ["l", "L"],
              ] as const).map(
                ([v, label]) => html`<button
                  type="button"
                  role="radio"
                  aria-checked=${weight === v ? "true" : "false"}
                  class="sk-seg-btn"
                  ?disabled=${this.readonly}
                  title=${v === "s" ? "Small" : v === "l" ? "Large" : "Medium"}
                  @click=${() => this.#commit({ weight: v })}
                >${label}</button>`,
              )}
            </div>
          </div>
          <div class="sk-opt">
            <span class="sk-opt-label">Line</span>
            <div class="sk-seg" role="radiogroup" aria-label="Decorative line">
              ${([
                ["none", "Off"],
                ["top", "Title↑"],
                ["bottom", "Title↓"],
                ["eyebrow-top", "Eyebrow↑"],
                ["eyebrow-bottom", "Eyebrow↓"],
              ] as const).map(
                ([v, label]) => html`<button
                  type="button"
                  role="radio"
                  aria-checked=${line === v ? "true" : "false"}
                  class="sk-seg-btn sk-seg-btn--wide"
                  ?disabled=${this.readonly}
                  @click=${() => this.#commit({ line: v })}
                >${label}</button>`,
              )}
            </div>
          </div>
        </div>

        <div
          class="sk-preview sk-preview--editable"
          data-weight=${weight}
          data-line=${line}
          data-align=${align}
          aria-live="polite"
        >
          ${position === "top" ? eyebrowBlock : nothing}
          <input
            class="sk-title"
            type="text"
            aria-label="Title"
            placeholder="Heading text"
            ?disabled=${this.readonly}
            .value=${title}
            @input=${(e: Event) => this.#commit({ text: (e.target as HTMLInputElement).value })}
          />
          ${position === "bottom" ? eyebrowBlock : nothing}
          <div class="sk-preview-caption">Preview · &lt;${element}&gt;</div>
        </div>
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .sk-heading {
        gap: var(--uui-size-space-3);
      }
      .sk-heading-tags {
        display: flex;
        flex-wrap: nowrap;
        gap: var(--uui-size-space-1);
        overflow-x: auto;
      }
      .sk-heading-tag {
        min-width: 2.1rem;
        flex: 0 0 auto;
        padding: 0.3rem 0.45rem;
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
      .sk-options {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3) var(--uui-size-space-4);
        align-items: center;
      }
      .sk-opt {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-2);
      }
      .sk-opt-label {
        font-size: var(--uui-type-small-size);
        font-weight: 600;
        color: var(--uui-color-text-alt);
        min-width: 3.5rem;
      }
      .sk-seg {
        display: inline-flex;
        border: 1px solid var(--uui-color-border);
        border-radius: 6px;
        overflow: hidden;
      }
      .sk-seg-btn {
        appearance: none;
        border: 0;
        border-right: 1px solid var(--uui-color-border);
        background: var(--uui-color-surface);
        color: inherit;
        font: inherit;
        font-size: 11px;
        font-weight: 600;
        padding: 0.28rem 0.45rem;
        cursor: pointer;
        min-width: 1.6rem;
      }
      .sk-seg-btn:last-child {
        border-right: 0;
      }
      .sk-seg-btn--wide {
        min-width: auto;
        padding-inline: 0.4rem;
      }
      .sk-seg-btn[aria-checked="true"] {
        background: color-mix(in srgb, var(--uui-color-selected) 14%, var(--uui-color-surface));
        color: var(--uui-color-selected);
      }
      .sk-preview--editable {
        display: flex;
        flex-direction: column;
        gap: 0.35rem;
        padding: var(--uui-size-space-3);
        border: 1px dashed var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface-alt, var(--uui-color-surface));
      }
      .sk-preview--editable[data-line="top"] .sk-title,
      .sk-preview--editable[data-line="bottom"] .sk-title,
      .sk-preview--editable[data-line="eyebrow-top"] .sk-eyebrow-input,
      .sk-preview--editable[data-line="eyebrow-bottom"] .sk-eyebrow-input {
        position: relative;
      }
      .sk-preview--editable[data-line="top"] .sk-title {
        box-shadow: inset 0 2px 0 var(--uui-color-selected);
        padding-top: 0.35rem;
      }
      .sk-preview--editable[data-line="bottom"] .sk-title {
        box-shadow: inset 0 -2px 0 var(--uui-color-selected);
        padding-bottom: 0.35rem;
      }
      .sk-preview--editable[data-line="eyebrow-top"] .sk-eyebrow-input {
        box-shadow: inset 0 2px 0 var(--uui-color-border-emphasis);
        padding-top: 0.25rem;
      }
      .sk-preview--editable[data-line="eyebrow-bottom"] .sk-eyebrow-input {
        box-shadow: inset 0 -2px 0 var(--uui-color-border-emphasis);
        padding-bottom: 0.25rem;
      }
      .sk-eyebrow-row {
        display: flex;
      }
      .sk-eyebrow-row[data-align="center"] {
        justify-content: center;
      }
      .sk-eyebrow-row[data-align="end"] {
        justify-content: flex-end;
      }
      .sk-eyebrow-input {
        width: min(100%, 22rem);
        border: 0;
        background: transparent;
        font: inherit;
        font-size: var(--uui-type-small-size);
        font-weight: 600;
        letter-spacing: 0.04em;
        text-transform: uppercase;
        color: var(--uui-color-text-alt);
        padding: 0;
      }
      .sk-eyebrow-input:focus {
        outline: none;
      }
      .sk-title {
        width: 100%;
        box-sizing: border-box;
        border: 0;
        background: transparent;
        font: inherit;
        font-weight: 600;
        line-height: 1.25;
        color: inherit;
        padding: 0;
        outline: none;
      }
      .sk-title::placeholder {
        color: var(--uui-color-text-alt);
        opacity: 0.7;
      }
      .sk-preview--editable[data-weight="s"] .sk-title {
        font-weight: 500;
        font-size: 1.05rem;
      }
      .sk-preview--editable[data-weight="m"] .sk-title {
        font-weight: 650;
        font-size: 1.25rem;
      }
      .sk-preview--editable[data-weight="l"] .sk-title {
        font-weight: 750;
        font-size: 1.55rem;
      }
      .sk-preview-caption {
        margin-top: 0.15rem;
        font-size: 11px;
        line-height: 1.2;
        color: var(--uui-color-text-alt);
        letter-spacing: 0.01em;
      }
    `,
  ];
}

function normalize(raw: unknown): HeadingValue {
  if (typeof raw === "string") {
    return { ...DEFAULT, text: raw };
  }
  if (raw && typeof raw === "object") {
    const o = raw as HeadingValue;
    return {
      schemaVersion: SCHEMA_VERSION,
      text: typeof o.text === "string" ? o.text : "",
      element: typeof o.element === "string" && DEFAULT_ELEMENTS.includes(o.element) ? o.element : "h2",
      eyebrow: typeof o.eyebrow === "string" ? o.eyebrow : "",
      eyebrowPosition: o.eyebrowPosition === "bottom" ? "bottom" : "top",
      eyebrowAlign: o.eyebrowAlign === "center" || o.eyebrowAlign === "end" ? o.eyebrowAlign : "start",
      weight: o.weight === "s" || o.weight === "l" ? o.weight : "m",
      line:
        o.line === "top" ||
        o.line === "bottom" ||
        o.line === "eyebrow-top" ||
        o.line === "eyebrow-bottom"
          ? o.line
          : "none",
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
