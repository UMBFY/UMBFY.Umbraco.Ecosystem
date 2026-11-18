import { html, customElement, property, state, css, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { SCHEMA_VERSION } from "../shared/contracts.js";
import { editorStyles } from "../shared/styles.js";
import { elementsFromConfig } from "../shared/typography.js";
import { controlStyles, onRadioKeys } from "../shared/visual-controls.js";

export type EyebrowPosition = "top" | "bottom" | "none";
export type EyebrowAlign = "start" | "center" | "end";
/** 0.87: "auto" follows the section's text alignment; Left / Centre / Right are explicit. */
export type HeadingAlign = "auto" | EyebrowAlign;
export type HeadingWeight = "s" | "m" | "l" | "d";
export type HeadingLine = "none" | "top" | "bottom" | "eyebrow-top" | "eyebrow-bottom";
export type HeadingLineWidth = "s" | "m" | "l";

export interface HeadingValue {
  schemaVersion: string;
  text?: string;
  element?: string;
  eyebrow?: string;
  eyebrowPosition?: EyebrowPosition;
  /** Resolved alignment, kept for views and renderers older than 0.87 ("start" also when following the section). */
  eyebrowAlign?: EyebrowAlign;
  align?: HeadingAlign;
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
  align: "auto",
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

const ALIGN_OPTIONS: readonly { value: HeadingAlign; label: string; help: string }[] = [
  { value: "auto", label: "Follow section", help: "Lines up with the section (Settings › Width & Alignment)" },
  { value: "start", label: "Left", help: "Always left, also in a centred section" },
  { value: "center", label: "Centre", help: "Always centred" },
  { value: "end", label: "Right", help: "Always right" },
];

const LINE_OPTIONS: readonly { value: HeadingLine; label: string; icon: "none" | "above-aa" | "below-aa" | "above-ey" | "below-ey" }[] = [
  { value: "none", label: "None", icon: "none" },
  { value: "top", label: "Above heading", icon: "above-aa" },
  { value: "bottom", label: "Below heading", icon: "below-aa" },
  { value: "eyebrow-top", label: "Above eyebrow", icon: "above-ey" },
  { value: "eyebrow-bottom", label: "Below eyebrow", icon: "below-ey" },
];

const POSITION_OPTIONS: readonly { value: EyebrowPosition; label: string }[] = [
  { value: "top", label: "Above" },
  { value: "bottom", label: "Below" },
  { value: "none", label: "Hidden" },
];

const LINE_WIDTH_OPTIONS: readonly { value: HeadingLineWidth; label: string }[] = [
  { value: "s", label: "Short" },
  { value: "m", label: "Medium" },
  { value: "l", label: "Long" },
];

/** Summary of the choices under "More heading options", e.g. "Eyebrow below · Line above heading". */
export function headingExtrasSummary(value: HeadingValue): string {
  const parts: string[] = [];
  const position = value.eyebrowPosition || "top";
  if (position === "bottom") parts.push("Eyebrow below");
  if (position === "none" && value.eyebrow?.trim()) parts.push("Eyebrow hidden");
  const line = value.line || "none";
  if (line !== "none") {
    const label = LINE_OPTIONS.find((o) => o.value === line)?.label ?? line;
    parts.push(`Line ${label.toLowerCase()}`);
  }
  return parts.length ? parts.join(" · ") : "Eyebrow position, decorative line";
}

/**
 * Heading editor (0.87): what is typed is always in view. The eyebrow and heading text are plain fields; tag, size
 * and alignment sit in one row of visual choices under them; eyebrow position and the decorative line are under
 * "More heading options". A live preview shows the result. Fits the Block Grid sidebar.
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

  #commit(patch: Partial<HeadingValue>): void {
    if (this.readonly) return;
    const next = { ...this._value, ...patch, schemaVersion: SCHEMA_VERSION };
    // Mirror the choice into eyebrowAlign, so a site that rolls back to an older version renders the same.
    next.eyebrowAlign = next.align === "center" || next.align === "end" ? next.align : "start";
    this._value = next;
    this.dispatchEvent(new UmbChangeEvent());
  }

  #effectiveLine(): HeadingLine {
    const line = this._value.line || "none";
    const position = this._value.eyebrowPosition || "top";
    const eyebrowOn = position !== "none" && !!(this._value.eyebrow ?? "").trim();
    if (!eyebrowOn && (line === "eyebrow-top" || line === "eyebrow-bottom")) return "none";
    return line;
  }

  override render() {
    const v = this._value;
    const element = this._elements.includes(v.element ?? "") ? v.element! : this._defaultElement;
    const eyebrow = v.eyebrow ?? "";
    const title = v.text ?? "";
    const align = v.align ?? "auto";
    const showEyebrow = (v.eyebrowPosition || "top") !== "none" && !!eyebrow.trim();

    return html`
      <fieldset class="sk-editor sk-heading" ?disabled=${this.readonly}>
        <legend class="vc-visually-hidden">Heading</legend>
        <label class="sk-field sk-field--stack">
          <span class="sk-field-label">Eyebrow <span class="sk-optional">optional</span></span>
          <input
            class="sk-input sk-input--eyebrow"
            type="text"
            .value=${eyebrow}
            placeholder="A short line above the heading, e.g. OUR SERVICES"
            @input=${(e: Event) => this.#commit({ eyebrow: (e.target as HTMLInputElement).value })}
          />
        </label>
        <label class="sk-field sk-field--stack">
          <span class="sk-field-label">Heading text</span>
          <textarea
            class="sk-textarea sk-textarea--title"
            data-weight=${v.weight || "m"}
            rows="1"
            .value=${title}
            placeholder="Write the heading"
            @input=${(e: Event) => this.#commit({ text: (e.target as HTMLTextAreaElement).value })}
          ></textarea>
        </label>

        <div class="sk-heading-row">
          ${this.#group("HTML tag", "sk-group--tags", this._elements.map((el) => ({
            value: el,
            label: el === "p" ? "P" : el.toUpperCase(),
            title: el === "p" ? "Paragraph: not a heading for search engines and screen readers" : el === "h1" ? "Heading 1: one per page, normally the hero" : `Heading ${el.slice(1)}`,
          })), element, (el) => this.#commit({ element: el }))}
          ${this.#group("Size", "", WEIGHT_OPTIONS.map((o) => ({ value: o.value, label: o.label, title: o.label })), v.weight || "m", (w) => this.#commit({ weight: w as HeadingWeight }))}
          ${this.#group("Alignment", "sk-group--align", ALIGN_OPTIONS.map((o) => ({
            value: o.value,
            label: o.label,
            title: `${o.label}: ${o.help}`,
            icon: html`<span class="sk-align-glyph sk-align-glyph--${o.value}" aria-hidden="true"><i></i><i></i><i></i></span>`,
          })), align, (a) => this.#commit({ align: a as HeadingAlign }))}
        </div>
        ${element === "h1"
          ? html`<p class="sk-note" role="status">Use one H1 per page, normally the page's main (hero) heading.</p>`
          : nothing}

        <details class="sk-more">
          <summary>
            <span class="sk-more-title">More heading options</span>
            <span class="sk-more-summary">${headingExtrasSummary(v)}</span>
          </summary>
          <div class="sk-more-body">${this.#extras(eyebrow)}</div>
        </details>

        ${this.#preview(title, eyebrow, showEyebrow, element)}
      </fieldset>
    `;
  }

  /** A labelled single-choice row (WAI-ARIA radio group: one tab stop, arrow keys move and select). */
  #group(
    label: string,
    cls: string,
    options: ReadonlyArray<{ value: string; label: string; title: string; icon?: unknown }>,
    current: string,
    onChange: (value: string) => void,
  ) {
    const stop = options.some((o) => o.value === current) ? current : options[0]?.value;
    // Icon-only choices say the current one in words next to the label.
    const named = options.some((o) => o.icon) ? options.find((o) => o.value === current)?.label : undefined;
    return html`<div class="sk-group ${cls}">
      <span class="sk-field-label">${label}${named ? html` <span class="sk-current">· ${named}</span>` : nothing}</span>
      <div class="sk-seg" role="radiogroup" aria-label=${label} @keydown=${onRadioKeys}>
        ${options.map(
          (o) => html`<button
            type="button"
            role="radio"
            class="sk-seg-btn"
            aria-checked=${o.value === current ? "true" : "false"}
            tabindex=${o.value === stop ? "0" : "-1"}
            title=${o.title}
            aria-label=${o.icon ? o.label : nothing}
            @click=${() => onChange(o.value)}
          >${o.icon ?? o.label}</button>`,
        )}
      </div>
    </div>`;
  }

  #extras(eyebrow: string) {
    const v = this._value;
    const position = v.eyebrowPosition || "top";
    const eyebrowOn = position !== "none" && !!eyebrow.trim();
    const line = v.line || "none";
    return html`
      ${this.#group("Eyebrow position", "", POSITION_OPTIONS.map((o) => ({ value: o.value, label: o.label, title: o.value === "none" ? "Keep the text but do not show it" : `${o.label} the heading` })), position, (p) => this.#commit({ eyebrowPosition: p as EyebrowPosition }))}
      ${eyebrow.trim() ? nothing : html`<p class="sk-note">Type an eyebrow above to show it.</p>`}
      <div class="sk-field sk-field--stack">
        <span class="sk-field-label" id="sk-line-label">Decorative line</span>
        <div class="sk-line-opts" role="radiogroup" aria-labelledby="sk-line-label" @keydown=${onRadioKeys}>
          ${LINE_OPTIONS.map((o) => {
            const eyebrowLine = o.value === "eyebrow-top" || o.value === "eyebrow-bottom";
            const unavailable = eyebrowLine && !eyebrowOn;
            return html`<button
              type="button"
              role="radio"
              aria-checked=${line === o.value ? "true" : "false"}
              aria-disabled=${unavailable ? "true" : "false"}
              tabindex=${line === o.value ? "0" : "-1"}
              class="sk-line-btn"
              title=${unavailable ? `${o.label}: needs a visible eyebrow` : o.label}
              @click=${() => {
                if (!unavailable) this.#commit({ line: o.value });
              }}
            >
              ${this.#lineIcon(o.icon)}
              <span class="sk-line-btn-label">${o.label}</span>
            </button>`;
          })}
        </div>
      </div>
      ${line !== "none"
        ? this.#group("Line width", "", LINE_WIDTH_OPTIONS.map((o) => ({ value: o.value, label: o.label, title: `${o.label} line` })), v.lineWidth || "m", (w) => this.#commit({ lineWidth: w as HeadingLineWidth }))
        : nothing}
    `;
  }

  #preview(title: string, eyebrow: string, showEyebrow: boolean, element: string) {
    const v = this._value;
    const line = this.#effectiveLine();
    const lineWidth = v.lineWidth || "m";
    const position = v.eyebrowPosition || "top";
    const align = v.align ?? "auto";
    const bar = html`<span class="sk-prev-line" data-width=${lineWidth} aria-hidden="true"></span>`;
    const eyebrowEl = showEyebrow
      ? html`<div class="sk-prev-eyebrow">
          ${line === "eyebrow-top" ? bar : nothing}
          <span class="sk-prev-eyebrow-text">${eyebrow}</span>
          ${line === "eyebrow-bottom" ? bar : nothing}
        </div>`
      : nothing;
    const titleEl = html`<div class="sk-prev-title">
      ${line === "top" ? bar : nothing}
      <span class="sk-prev-title-text">${title.trim() ? title : html`<span class="sk-prev-empty">Heading text</span>`}</span>
      ${line === "bottom" ? bar : nothing}
    </div>`;
    const caption = [element.toUpperCase(), WEIGHT_OPTIONS.find((o) => o.value === (v.weight || "m"))?.label, ALIGN_OPTIONS.find((o) => o.value === align)?.label]
      .filter(Boolean)
      .join(" · ");

    return html`
      <div class="sk-preview" data-weight=${v.weight || "m"} data-align=${align === "auto" ? "start" : align} aria-hidden="true">
        <span class="sk-preview-caption">Preview · ${caption}</span>
        ${position === "top" ? eyebrowEl : nothing}
        ${titleEl}
        ${position === "bottom" ? eyebrowEl : nothing}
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
    controlStyles,
    css`
      .sk-heading {
        gap: var(--uui-size-space-3);
        min-width: 0;
        max-width: 100%;
        border: 0;
        padding: 0;
        margin: 0;
      }
      .sk-field--stack {
        display: grid;
        gap: 4px;
        margin: 0;
      }
      .sk-field-label {
        font-size: 12px;
        font-weight: 600;
        color: var(--uui-color-text-alt);
      }
      .sk-optional {
        font-weight: 400;
        opacity: 0.8;
      }
      .sk-textarea,
      .sk-input {
        width: 100%;
        box-sizing: border-box;
        border: 1px solid var(--uui-color-border-standalone, var(--uui-color-border));
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: inherit;
        font: inherit;
        padding: 0.45rem 0.6rem;
        max-width: 100%;
      }
      .sk-input--eyebrow {
        font-size: 12.5px;
        letter-spacing: 0.03em;
      }
      .sk-textarea--title {
        resize: vertical;
        field-sizing: content;
        min-height: 2.4rem;
        line-height: 1.25;
        font-weight: 650;
        font-size: 1.1rem;
      }
      .sk-textarea--title[data-weight="s"] { font-size: 1rem; font-weight: 550; }
      .sk-textarea--title[data-weight="l"] { font-size: 1.25rem; font-weight: 700; }
      .sk-textarea--title[data-weight="d"] { font-size: 1.4rem; font-weight: 800; }
      .sk-textarea:focus,
      .sk-input:focus {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 1px;
      }

      /* —— Tag / size / alignment row —— */
      .sk-heading-row {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3) var(--uui-size-space-4);
        align-items: flex-end;
      }
      .sk-group {
        display: grid;
        gap: 4px;
        min-width: 0;
        justify-items: start;
      }
      .sk-current {
        font-weight: 400;
      }
      .sk-seg {
        display: inline-flex;
        flex-wrap: wrap;
        border: 1px solid var(--uui-color-border);
        border-radius: 8px;
        overflow: hidden;
        background: var(--uui-color-surface);
        max-width: 100%;
      }
      .sk-seg-btn {
        appearance: none;
        border: 0;
        border-inline-end: 1px solid var(--uui-color-border);
        background: transparent;
        color: inherit;
        font: inherit;
        font-size: 12px;
        font-weight: 600;
        min-height: 30px;
        padding: 0 0.6rem;
        cursor: pointer;
        white-space: nowrap;
        display: inline-grid;
        place-items: center;
      }
      .sk-seg-btn:last-child {
        border-inline-end: 0;
      }
      .sk-group--tags .sk-seg-btn {
        min-width: 2.1rem;
        padding: 0 0.35rem;
      }
      .sk-seg-btn:hover {
        background: var(--uui-color-surface-emphasis);
      }
      .sk-seg-btn:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: -2px;
      }
      .sk-seg-btn[aria-checked="true"] {
        background: color-mix(in srgb, var(--uui-color-selected) 14%, var(--uui-color-surface));
        color: var(--uui-color-selected);
        box-shadow: inset 0 -2px 0 var(--uui-color-selected);
      }
      fieldset:disabled .sk-seg-btn,
      fieldset:disabled .sk-line-btn {
        cursor: not-allowed;
        opacity: 0.6;
      }

      /* Alignment glyphs: three lines, aligned like the text; "Follow section" shows a centred block with arrows. */
      .sk-align-glyph {
        display: grid;
        gap: 2px;
        width: 16px;
      }
      .sk-align-glyph i {
        display: block;
        height: 2px;
        border-radius: 1px;
        background: currentColor;
      }
      .sk-align-glyph i:nth-child(2) { width: 65%; }
      .sk-align-glyph i:nth-child(3) { width: 85%; }
      .sk-align-glyph--center { justify-items: center; }
      .sk-align-glyph--end { justify-items: end; }
      .sk-align-glyph--auto {
        justify-items: center;
        width: 18px;
        padding: 1px;
        border: 1px dashed currentColor;
        border-radius: 3px;
        box-sizing: border-box;
      }
      .sk-align-glyph--auto i { height: 1.5px; opacity: 0.8; }

      .sk-note {
        margin: 0;
        font-size: 12px;
        color: var(--uui-color-text-alt);
      }

      /* —— More options —— */
      .sk-more {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
      }
      .sk-more > summary {
        display: grid;
        gap: 1px;
        padding: 0.5rem 0.75rem;
        cursor: pointer;
        list-style: none;
        position: relative;
        padding-inline-end: 2rem;
      }
      .sk-more > summary::-webkit-details-marker { display: none; }
      .sk-more > summary::after {
        content: "";
        position: absolute;
        inset-inline-end: 0.85rem;
        top: 50%;
        width: 0.45rem;
        height: 0.45rem;
        border-right: 2px solid currentColor;
        border-bottom: 2px solid currentColor;
        transform: translateY(-70%) rotate(45deg);
        opacity: 0.55;
      }
      .sk-more[open] > summary::after { transform: translateY(-25%) rotate(-135deg); }
      .sk-more > summary:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: -2px;
      }
      .sk-more-title {
        font-weight: 600;
        font-size: 12.5px;
      }
      .sk-more-summary {
        font-size: 11px;
        color: var(--uui-color-text-alt);
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }
      .sk-more-body {
        display: grid;
        gap: var(--uui-size-space-3);
        padding: 0.75rem;
        border-top: 1px solid var(--uui-color-border);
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
      }
      .sk-preview-caption {
        font-size: 10.5px;
        font-weight: 600;
        letter-spacing: 0.04em;
        text-transform: uppercase;
        color: var(--uui-color-text-alt);
        text-align: start;
        align-self: stretch;
      }
      .sk-preview[data-align="center"] { text-align: center; align-items: center; }
      .sk-preview[data-align="end"] { text-align: end; align-items: flex-end; }
      .sk-prev-eyebrow,
      .sk-prev-title {
        display: flex;
        flex-direction: column;
        gap: 0.25rem;
        max-width: 100%;
        align-items: inherit;
      }
      .sk-prev-eyebrow-text {
        font-size: 11.5px;
        font-weight: 600;
        letter-spacing: 0.06em;
        text-transform: uppercase;
        color: var(--uui-color-text-alt);
      }
      .sk-prev-title-text { line-height: 1.25; }
      .sk-prev-empty {
        color: var(--uui-color-text-alt);
        opacity: 0.7;
        font-weight: 500;
      }
      .sk-preview[data-weight="s"] .sk-prev-title-text { font-weight: 550; font-size: 1.05rem; }
      .sk-preview[data-weight="m"] .sk-prev-title-text { font-weight: 650; font-size: 1.25rem; }
      .sk-preview[data-weight="l"] .sk-prev-title-text { font-weight: 750; font-size: 1.45rem; }
      .sk-preview[data-weight="d"] .sk-prev-title-text { font-weight: 800; font-size: 1.7rem; }
      .sk-prev-line {
        display: block;
        height: 3px;
        border-radius: 1px;
        background: var(--uui-color-selected);
        max-width: 100%;
      }
      .sk-prev-line[data-width="s"] { width: 40px; }
      .sk-prev-line[data-width="m"] { width: 80px; }
      .sk-prev-line[data-width="l"] { width: 120px; }

      /* —— Decorative line tiles —— */
      .sk-line-opts {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(5.25rem, 1fr));
        gap: 6px;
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
      .sk-line-btn[aria-disabled="true"] {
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
      .sk-line-icon--none { font-size: 0.95rem; opacity: 0.7; }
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
      // Before 0.87 there was no "align": "start" (the default) followed the section, centre / end were fixed.
      align:
        o.align === "auto" || o.align === "start" || o.align === "center" || o.align === "end"
          ? o.align
          : o.eyebrowAlign === "center" || o.eyebrowAlign === "end"
            ? o.eyebrowAlign
            : "auto",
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
