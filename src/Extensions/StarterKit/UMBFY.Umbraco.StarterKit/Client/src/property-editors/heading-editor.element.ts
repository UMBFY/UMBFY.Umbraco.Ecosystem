import { html, customElement, property, state, css, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { SCHEMA_VERSION } from "../shared/contracts.js";
import { editorStyles } from "../shared/styles.js";
import { elementsFromConfig } from "../shared/typography.js";

export type EyebrowPosition = "top" | "bottom" | "none";
export type EyebrowAlign = "start" | "center" | "end";
export type HeadingWeight = "s" | "m" | "l" | "d";
export type HeadingLine = "none" | "top" | "bottom" | "eyebrow-top" | "eyebrow-bottom";
export type HeadingLineWidth = "s" | "m" | "l";

export interface HeadingValue {
  schemaVersion: string;
  text?: string;
  element?: string;
  eyebrow?: string;
  eyebrowPosition?: EyebrowPosition;
  eyebrowAlign?: EyebrowAlign;
  weight?: HeadingWeight;
  line?: HeadingLine;
  lineWidth?: HeadingLineWidth;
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
  lineWidth: "m",
};
const DEFAULT_ELEMENTS = ["h1", "h2", "h3", "h4", "h5", "h6", "p"];

const WEIGHT_OPTIONS: readonly { value: HeadingWeight; label: string }[] = [
  { value: "s", label: "Small" },
  { value: "m", label: "Medium" },
  { value: "l", label: "Large" },
  { value: "d", label: "Display" },
];

const LINE_OPTIONS: readonly { value: HeadingLine; label: string; icon: "none" | "above-aa" | "below-aa" | "above-ey" | "below-ey" }[] = [
  { value: "none", label: "None", icon: "none" },
  { value: "top", label: "Above heading", icon: "above-aa" },
  { value: "bottom", label: "Below heading", icon: "below-aa" },
  { value: "eyebrow-top", label: "Above eyebrow", icon: "above-ey" },
  { value: "eyebrow-bottom", label: "Below eyebrow", icon: "below-ey" },
];

/**
 * Compact Heading editor: live preview + a single Heading Settings accordion
 * (SK-UX-HEADING-01). Fits the native Block Grid sidebar.
 */
@customElement("umbfy-sk-heading-editor")
export class UmbfySkHeadingEditorElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = normalizeHeadingValue(raw);
  }

  public get value(): HeadingValue {
    return this._value;
  }

  #config?: UmbPropertyEditorConfigCollection;

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this.#config = config;
    const fromConfig = elementsFromConfig(config?.getValueByAlias<unknown>("elements"));
    this._elements = fromConfig.length ? fromConfig.filter((e) => e !== "span" && e !== "div") : [...DEFAULT_ELEMENTS];
    this._defaultElement = config?.getValueByAlias<string>("defaultElement") || this._elements[0] || "h2";
  }

  public get config(): UmbPropertyEditorConfigCollection | undefined {
    return this.#config;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: HeadingValue = { ...DEFAULT };
  @state() private _elements: string[] = [...DEFAULT_ELEMENTS];
  @state() private _defaultElement = "h2";
  /** Accordion open state is UI-only — never written into the content value. */
  @state() private _settingsOpen = false;

  #commit(patch: Partial<HeadingValue>): void {
    if (this.readonly) return;
    this._value = { ...this._value, ...patch, schemaVersion: SCHEMA_VERSION };
    this.dispatchEvent(new UmbChangeEvent());
  }

  #tagChip(el: string): string {
    return el === "p" ? "P" : el.toUpperCase();
  }

  #weightLabel(w: HeadingWeight): string {
    return WEIGHT_OPTIONS.find((o) => o.value === w)?.label ?? "Medium";
  }

  #lineLabel(line: HeadingLine): string {
    return LINE_OPTIONS.find((o) => o.value === line)?.label ?? "None";
  }

  #eyebrowLabel(p: EyebrowPosition): string {
    if (p === "bottom") return "Below heading";
    if (p === "none") return "No eyebrow";
    return "Above heading";
  }

  #summary(): string {
    const element = (this._value.element || this._defaultElement).toUpperCase();
    const weight = this.#weightLabel(this._value.weight || "m");
    const line = this._value.line || "none";
    const third = line !== "none" ? this.#lineLabel(line) : this.#eyebrowLabel(this._value.eyebrowPosition || "top");
    return `${element} · ${weight} · ${third}`;
  }

  #effectiveLine(): HeadingLine {
    const line = this._value.line || "none";
    const position = this._value.eyebrowPosition || "top";
    const eyebrowOn = position !== "none" && !!(this._value.eyebrow ?? "").trim();
    if (!eyebrowOn && (line === "eyebrow-top" || line === "eyebrow-bottom")) return "none";
    return line;
  }

  #eyebrowEnabled(): boolean {
    return (this._value.eyebrowPosition || "top") !== "none";
  }

  override render() {
    const element = this._value.element || this._defaultElement;
    const position = this._value.eyebrowPosition || "top";
    const align = this._value.eyebrowAlign || "start";
    const weight = this._value.weight || "m";
    const line = this._value.line || "none";
    const lineWidth = this._value.lineWidth || "m";
    const effectiveLine = this.#effectiveLine();
    const eyebrow = this._value.eyebrow ?? "";
    const title = this._value.text ?? "";
    const showEyebrow = this.#eyebrowEnabled() && !!eyebrow.trim();
    const lineEnabled = line !== "none";

    return html`
      <div class="sk-editor sk-heading">
        <div class="sk-heading-label">Heading</div>
        ${this.#preview(title, eyebrow, showEyebrow, position, align, weight, effectiveLine, lineWidth, element)}

        <section class="sk-acc" ?data-open=${this._settingsOpen}>
          <h3 class="sk-acc-heading">
            <button
              type="button"
              class="sk-acc-head"
              id="sk-heading-settings-head"
              aria-expanded=${this._settingsOpen ? "true" : "false"}
              aria-controls="sk-heading-settings"
              @click=${() => {
                this._settingsOpen = !this._settingsOpen;
              }}
            >
              <span class="sk-acc-text">
                <span class="sk-acc-title">Heading Settings</span>
                <span class="sk-acc-summary">${this.#summary()}</span>
              </span>
              <span class="sk-acc-chevron" aria-hidden="true"></span>
            </button>
          </h3>
          ${this._settingsOpen
            ? html`<div
                class="sk-acc-body"
                id="sk-heading-settings"
                role="region"
                aria-labelledby="sk-heading-settings-head"
              >
                ${this.#settings(element, position, align, weight, line, lineWidth, eyebrow, title, lineEnabled)}
              </div>`
            : nothing}
        </section>
      </div>
    `;
  }

  #preview(
    title: string,
    eyebrow: string,
    showEyebrow: boolean,
    position: EyebrowPosition,
    align: EyebrowAlign,
    weight: HeadingWeight,
    line: HeadingLine,
    lineWidth: HeadingLineWidth,
    element: string,
  ) {
    const eyebrowEl = showEyebrow
      ? html`<div class="sk-prev-eyebrow" data-line=${line === "eyebrow-top" || line === "eyebrow-bottom" ? line : "none"}>
          ${line === "eyebrow-top" ? html`<span class="sk-prev-line" data-width=${lineWidth} aria-hidden="true"></span>` : nothing}
          <span class="sk-prev-eyebrow-text">${eyebrow}</span>
          ${line === "eyebrow-bottom" ? html`<span class="sk-prev-line" data-width=${lineWidth} aria-hidden="true"></span>` : nothing}
        </div>`
      : nothing;

    const titleEl = html`<div class="sk-prev-title" data-line=${line === "top" || line === "bottom" ? line : "none"}>
      ${line === "top" ? html`<span class="sk-prev-line" data-width=${lineWidth} aria-hidden="true"></span>` : nothing}
      <span class="sk-prev-title-text">${title.trim() ? title : html`<span class="sk-prev-empty">Heading text</span>`}</span>
      ${line === "bottom" ? html`<span class="sk-prev-line" data-width=${lineWidth} aria-hidden="true"></span>` : nothing}
    </div>`;

    return html`
      <div
        class="sk-preview"
        data-weight=${weight}
        data-align=${align}
        aria-live="polite"
        aria-label=${`Preview · ${element}`}
      >
        ${position === "top" || position === "none" ? eyebrowEl : nothing}
        ${titleEl}
        ${position === "bottom" ? eyebrowEl : nothing}
      </div>
    `;
  }

  #settings(
    element: string,
    position: EyebrowPosition,
    align: EyebrowAlign,
    weight: HeadingWeight,
    line: HeadingLine,
    lineWidth: HeadingLineWidth,
    eyebrow: string,
    title: string,
    lineEnabled: boolean,
  ) {
    const eyebrowOn = this.#eyebrowEnabled();

    return html`
      <label class="sk-field sk-field--stack">
        <span class="sk-field-label">Heading text</span>
        <textarea
          class="sk-textarea"
          rows="2"
          ?disabled=${this.readonly}
          .value=${title}
          placeholder="Heading text"
          aria-label="Heading text"
          @input=${(e: Event) => this.#commit({ text: (e.target as HTMLTextAreaElement).value })}
        ></textarea>
      </label>

      <div class="sk-field sk-field--stack">
        <span class="sk-field-label" id="sk-tag-label">HTML tag</span>
        <div class="sk-chips sk-chips--tags" role="radiogroup" aria-labelledby="sk-tag-label">
          ${this._elements.map(
            (el) => html`<button
              type="button"
              role="radio"
              aria-checked=${element === el ? "true" : "false"}
              aria-label=${el === "p" ? "Paragraph" : `Heading ${el.slice(1)}`}
              class="sk-chip"
              ?disabled=${this.readonly}
              @click=${() => this.#commit({ element: el })}
            >${this.#tagChip(el)}</button>`,
          )}
        </div>
      </div>

      <div class="sk-field sk-field--stack">
        <span class="sk-field-label" id="sk-type-label">Typography</span>
        <div class="sk-chips" role="radiogroup" aria-labelledby="sk-type-label">
          ${WEIGHT_OPTIONS.map(
            (o) => html`<button
              type="button"
              role="radio"
              aria-checked=${weight === o.value ? "true" : "false"}
              class="sk-chip"
              ?disabled=${this.readonly}
              @click=${() => this.#commit({ weight: o.value })}
            >${o.label}</button>`,
          )}
        </div>
      </div>

      <div class="sk-field sk-field--stack">
        <span class="sk-field-label">Eyebrow</span>
        <input
          class="sk-input"
          type="text"
          ?disabled=${this.readonly}
          .value=${eyebrow}
          placeholder="Optional eyebrow"
          aria-label="Eyebrow text"
          @input=${(e: Event) => this.#commit({ eyebrow: (e.target as HTMLInputElement).value })}
        />
        <div class="sk-chips" role="radiogroup" aria-label="Eyebrow position">
          ${([
            ["top", "Top"],
            ["bottom", "Bottom"],
            ["none", "None"],
          ] as const).map(
            ([v, label]) => html`<button
              type="button"
              role="radio"
              aria-checked=${position === v ? "true" : "false"}
              class="sk-chip"
              ?disabled=${this.readonly}
              @click=${() => this.#commit({ eyebrowPosition: v })}
            >${label}</button>`,
          )}
        </div>
      </div>

      <div class="sk-field sk-field--stack">
        <span class="sk-field-label" id="sk-line-label">Decorative line</span>
        <div class="sk-line-opts" role="radiogroup" aria-labelledby="sk-line-label">
          ${LINE_OPTIONS.map((o) => {
            const eyebrowLine = o.value === "eyebrow-top" || o.value === "eyebrow-bottom";
            const disabled = this.readonly || (eyebrowLine && !eyebrowOn);
            return html`<button
              type="button"
              role="radio"
              aria-checked=${line === o.value ? "true" : "false"}
              aria-label=${o.label}
              class="sk-line-btn"
              title=${o.label}
              ?disabled=${disabled}
              @click=${() => this.#commit({ line: o.value })}
            >
              ${this.#lineIcon(o.icon)}
              <span class="sk-line-btn-label">${o.label}</span>
            </button>`;
          })}
        </div>
      </div>

      ${lineEnabled
        ? html`<div class="sk-field sk-field--stack">
            <span class="sk-field-label" id="sk-linewidth-label">Line width</span>
            <div class="sk-chips" role="radiogroup" aria-labelledby="sk-linewidth-label">
              ${([
                ["s", "Short"],
                ["m", "Medium"],
                ["l", "Long"],
              ] as const).map(
                ([v, label]) => html`<button
                  type="button"
                  role="radio"
                  aria-checked=${lineWidth === v ? "true" : "false"}
                  class="sk-chip"
                  ?disabled=${this.readonly}
                  @click=${() => this.#commit({ lineWidth: v })}
                >${label}</button>`,
              )}
            </div>
          </div>`
        : nothing}

      <div class="sk-field sk-field--stack">
        <span class="sk-field-label" id="sk-align-label">Alignment</span>
        <div class="sk-chips" role="radiogroup" aria-labelledby="sk-align-label">
          ${([
            ["start", "Left"],
            ["center", "Center"],
            ["end", "Right"],
          ] as const).map(
            ([v, label]) => html`<button
              type="button"
              role="radio"
              aria-checked=${align === v ? "true" : "false"}
              class="sk-chip"
              ?disabled=${this.readonly}
              title=${label}
              aria-label=${label}
              @click=${() => this.#commit({ eyebrowAlign: v })}
            >${label}</button>`,
          )}
        </div>
      </div>
    `;
  }

  #lineIcon(kind: "none" | "above-aa" | "below-aa" | "above-ey" | "below-ey") {
    if (kind === "none") {
      return html`<span class="sk-line-icon sk-line-icon--none" aria-hidden="true">∅</span>`;
    }
    const mark = kind.includes("ey") ? "Ey" : "Aa";
    const above = kind.startsWith("above");
    return html`<span class="sk-line-icon" aria-hidden="true">
      ${above ? html`<span class="sk-line-icon-bar"></span>` : nothing}
      <span class="sk-line-icon-mark">${mark}</span>
      ${!above ? html`<span class="sk-line-icon-bar"></span>` : nothing}
    </span>`;
  }

  static override styles = [
    editorStyles,
    css`
      .sk-heading {
        gap: var(--uui-size-space-3);
        min-width: 0;
        max-width: 100%;
      }
      .sk-heading-label {
        font-size: var(--uui-type-small-size);
        font-weight: 700;
        color: var(--uui-color-text);
      }

      /* —— Live preview —— */
      .sk-preview {
        display: flex;
        flex-direction: column;
        gap: 0.35rem;
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border: 1px dashed var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface-alt, var(--uui-color-surface));
        min-width: 0;
        overflow-wrap: anywhere;
        word-break: break-word;
      }
      .sk-preview[data-align="center"] {
        text-align: center;
        align-items: center;
      }
      .sk-preview[data-align="end"] {
        text-align: end;
        align-items: flex-end;
      }
      .sk-prev-eyebrow {
        display: flex;
        flex-direction: column;
        gap: 0.2rem;
        max-width: 100%;
      }
      .sk-prev-eyebrow-text {
        font-size: var(--uui-type-small-size);
        font-weight: 600;
        letter-spacing: 0.04em;
        text-transform: uppercase;
        color: var(--uui-color-text-alt);
      }
      .sk-prev-title {
        display: flex;
        flex-direction: column;
        gap: 0.25rem;
        max-width: 100%;
      }
      .sk-prev-title-text {
        font-weight: 650;
        line-height: 1.25;
        color: inherit;
      }
      .sk-prev-empty {
        color: var(--uui-color-text-alt);
        opacity: 0.7;
        font-weight: 500;
      }
      .sk-preview[data-weight="s"] .sk-prev-title-text {
        font-weight: 500;
        font-size: 1.05rem;
      }
      .sk-preview[data-weight="m"] .sk-prev-title-text {
        font-weight: 650;
        font-size: 1.25rem;
      }
      .sk-preview[data-weight="l"] .sk-prev-title-text {
        font-weight: 750;
        font-size: 1.45rem;
      }
      .sk-preview[data-weight="d"] .sk-prev-title-text {
        font-weight: 800;
        font-size: 1.7rem;
      }
      .sk-prev-line {
        display: block;
        height: 3px;
        border-radius: 1px;
        background: var(--uui-color-selected);
        max-width: 100%;
      }
      .sk-prev-line[data-width="s"] {
        width: var(--umbfy-heading-line-short, 40px);
      }
      .sk-prev-line[data-width="m"] {
        width: var(--umbfy-heading-line-medium, 80px);
      }
      .sk-prev-line[data-width="l"] {
        width: var(--umbfy-heading-line-long, 120px);
      }
      .sk-preview[data-align="center"] .sk-prev-line {
        margin-inline: auto;
      }
      .sk-preview[data-align="end"] .sk-prev-line {
        margin-inline-start: auto;
      }

      /* —— Single accordion —— */
      .sk-acc {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        min-width: 0;
      }
      .sk-acc-heading {
        margin: 0;
        font: inherit;
      }
      .sk-acc-head {
        appearance: none;
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        width: 100%;
        box-sizing: border-box;
        border: 0;
        background: transparent;
        color: inherit;
        font: inherit;
        text-align: start;
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        cursor: pointer;
      }
      .sk-acc-head:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: -2px;
      }
      .sk-acc-text {
        display: flex;
        flex-direction: column;
        gap: 0.1rem;
        min-width: 0;
        flex: 1;
      }
      .sk-acc-title {
        font-weight: 700;
        font-size: var(--uui-type-small-size);
      }
      .sk-acc-summary {
        font-size: 11px;
        line-height: 1.3;
        color: var(--uui-color-text-alt);
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }
      .sk-acc-chevron {
        flex: 0 0 auto;
        width: 0.55rem;
        height: 0.55rem;
        border-right: 2px solid currentColor;
        border-bottom: 2px solid currentColor;
        transform: rotate(45deg);
        opacity: 0.55;
        transition: transform 0.15s ease;
      }
      .sk-acc[data-open] .sk-acc-chevron {
        transform: rotate(-135deg);
        margin-top: 0.25rem;
      }
      .sk-acc-body {
        display: grid;
        gap: var(--uui-size-space-4);
        padding: 0 var(--uui-size-space-4) var(--uui-size-space-4);
        border-top: 1px solid var(--uui-color-border);
        padding-top: var(--uui-size-space-3);
        min-width: 0;
      }

      /* —— Fields —— */
      .sk-field--stack {
        display: grid;
        gap: var(--uui-size-space-2);
      }
      .sk-field-label {
        font-size: var(--uui-type-small-size);
        font-weight: 600;
        color: var(--uui-color-text-alt);
      }
      .sk-textarea,
      .sk-input {
        width: 100%;
        box-sizing: border-box;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: inherit;
        font: inherit;
        padding: 0.4rem 0.55rem;
        resize: vertical;
        max-width: 100%;
      }
      .sk-textarea:focus,
      .sk-input:focus {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 1px;
      }
      .sk-chips {
        display: inline-flex;
        flex-wrap: wrap;
        gap: 0;
        border: 1px solid var(--uui-color-border);
        border-radius: 8px;
        overflow: hidden;
        width: fit-content;
        max-width: 100%;
      }
      .sk-chips--tags {
        display: grid;
        grid-template-columns: repeat(7, minmax(0, 1fr));
        width: 100%;
        overflow: hidden;
      }
      .sk-chip {
        appearance: none;
        border: 0;
        border-right: 1px solid var(--uui-color-border);
        background: var(--uui-color-surface);
        color: inherit;
        font: inherit;
        font-size: 12px;
        font-weight: 600;
        padding: 0.35rem 0.55rem;
        cursor: pointer;
        white-space: nowrap;
      }
      .sk-chips--tags .sk-chip {
        border-right: 1px solid var(--uui-color-border);
        text-align: center;
        padding-inline: 0.25rem;
      }
      .sk-chip:last-child {
        border-right: 0;
      }
      .sk-chip:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: -2px;
        z-index: 1;
      }
      .sk-chip[aria-checked="true"] {
        background: color-mix(in srgb, var(--uui-color-selected) 14%, var(--uui-color-surface));
        color: var(--uui-color-selected);
      }
      .sk-chip:disabled {
        opacity: 0.45;
        cursor: not-allowed;
      }

      .sk-line-opts {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(5.5rem, 1fr));
        gap: var(--uui-size-space-2);
      }
      .sk-line-btn {
        appearance: none;
        display: flex;
        flex-direction: column;
        align-items: center;
        gap: 0.25rem;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: inherit;
        font: inherit;
        font-size: 11px;
        font-weight: 600;
        padding: 0.4rem 0.35rem;
        cursor: pointer;
        min-width: 0;
      }
      .sk-line-btn:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 1px;
      }
      .sk-line-btn[aria-checked="true"] {
        border-color: var(--uui-color-selected);
        background: color-mix(in srgb, var(--uui-color-selected) 12%, var(--uui-color-surface));
        color: var(--uui-color-selected);
      }
      .sk-line-btn:disabled {
        opacity: 0.4;
        cursor: not-allowed;
      }
      .sk-line-btn-label {
        text-align: center;
        line-height: 1.2;
        overflow-wrap: anywhere;
      }
      .sk-line-icon {
        display: flex;
        flex-direction: column;
        align-items: center;
        gap: 0.15rem;
        min-height: 1.6rem;
        justify-content: center;
      }
      .sk-line-icon--none {
        font-size: 0.95rem;
        opacity: 0.7;
      }
      .sk-line-icon-bar {
        display: block;
        width: 1.1rem;
        height: 2px;
        background: currentColor;
        border-radius: 1px;
      }
      .sk-line-icon-mark {
        font-size: 11px;
        font-weight: 700;
        letter-spacing: 0.02em;
        line-height: 1;
      }

      @container (max-width: 20rem) {
        .sk-chips--tags {
          grid-template-columns: repeat(4, minmax(0, 1fr));
        }
      }
      @media (max-width: 22rem) {
        .sk-chips--tags {
          grid-template-columns: repeat(4, minmax(0, 1fr));
        }
      }
    `,
  ];
}

/** Normalize stored / legacy heading values for the editor (exported for unit tests). */
export function normalizeHeadingValue(raw: unknown): HeadingValue {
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
      eyebrowPosition:
        o.eyebrowPosition === "bottom" || o.eyebrowPosition === "none" ? o.eyebrowPosition : "top",
      eyebrowAlign: o.eyebrowAlign === "center" || o.eyebrowAlign === "end" ? o.eyebrowAlign : "start",
      weight: o.weight === "s" || o.weight === "l" || o.weight === "d" ? o.weight : "m",
      line:
        o.line === "top" ||
        o.line === "bottom" ||
        o.line === "eyebrow-top" ||
        o.line === "eyebrow-bottom"
          ? o.line
          : "none",
      lineWidth: o.lineWidth === "s" || o.lineWidth === "l" ? o.lineWidth : "m",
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
