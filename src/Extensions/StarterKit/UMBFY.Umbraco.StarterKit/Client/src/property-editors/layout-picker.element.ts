import { html, css, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import {
  SCHEMA_VERSION,
  type LayoutStyleValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { CONTAINER_WIDTHS } from "../shared/tokens.js";
import { controlStyles, optionGrid } from "../shared/visual-controls.js";

const DEFAULT: LayoutStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  mode: "inherit",
};

type LayoutField = "containerWidth" | "textAlignment" | "contentAlignment";

/** Widths offered; "default" is stored by older values and renders the same as Standard. */
const WIDTHS = CONTAINER_WIDTHS.filter((w) => w.id !== "default");

const TEXT_ALIGN = [
  { value: "start", label: "Left" },
  { value: "center", label: "Centre" },
  { value: "end", label: "Right" },
] as const;

const VERTICAL_ALIGN = [
  { value: "start", label: "Top" },
  { value: "center", label: "Centre" },
  { value: "end", label: "Bottom" },
  { value: "stretch", label: "Stretch" },
] as const;

/**
 * Sets (or with null clears) one choice and keeps every other field of the value, including ones this editor does
 * not show (media position, grid fields). With nothing left that renders, the value goes back to inherit.
 * Exported for tests.
 */
export function applyLayoutChoice(current: LayoutStyleValue, field: LayoutField, value: string | null): LayoutStyleValue {
  const next: LayoutStyleValue = { ...current, schemaVersion: SCHEMA_VERSION, mode: "preset", [field]: value ?? undefined };
  if (value === null) delete next[field];
  const rendered = next.containerWidth || next.textAlignment || next.contentAlignment || next.mediaPosition;
  return rendered ? next : { schemaVersion: SCHEMA_VERSION, mode: "inherit" };
}

/** Plain-language summary, e.g. "Wide · Centred text". */
export function layoutSummary(value: LayoutStyleValue): string {
  if (value.mode === "inherit") return "Block defaults";
  const width = value.containerWidth === "default" ? "Standard" : CONTAINER_WIDTHS.find((w) => w.id === value.containerWidth)?.label;
  const text = TEXT_ALIGN.find((a) => a.value === value.textAlignment)?.label;
  const vertical = VERTICAL_ALIGN.find((a) => a.value === value.contentAlignment)?.label;
  const parts = [width ? `${width} width` : null, text ? `${text} text` : null, vertical ? `Content ${vertical.toLowerCase()}` : null].filter(Boolean);
  return parts.length ? parts.join(" · ") : "Block defaults";
}

/**
 * Width & Alignment (0.87): three visual choices, each with a Default that keeps the block's own design. Picking
 * one never changes another (before 0.87 a first choice also fixed the width at Standard).
 */
@customElement("umbfy-sk-layout-picker")
export class UmbfySkLayoutPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(normalizeValue<LayoutStyleValue>(raw, DEFAULT));
  }

  public get value(): LayoutStyleValue {
    return this._value;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state()
  private _value: LayoutStyleValue = { ...DEFAULT };

  #set(field: LayoutField, value: string | null): void {
    if (this.readonly) return;
    this._value = withSchemaVersion(applyLayoutChoice(this._value, field, value));
    this.dispatchEvent(new UmbChangeEvent());
  }

  #reset(): void {
    if (this.readonly) return;
    this._value = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    const v = this._value;
    const preset = v.mode !== "inherit";
    const width = preset ? (v.containerWidth === "default" ? "standard" : v.containerWidth) : undefined;
    const widthBar = (percent: number) => html`<span class="lp-width"><i style=${`width:${percent}%`}></i></span>`;
    const textGlyph = (value: string) => html`<span class="lp-text lp-text--${value}"><i></i><i></i><i></i></span>`;
    const boxGlyph = (value: string) => html`<span class="lp-box lp-box--${value}"><i></i></span>`;

    return html`
      <fieldset class="sk-editor lp" ?disabled=${this.readonly}>
        <legend class="vc-visually-hidden">Width and alignment</legend>
        <div class="sk-status">
          <span class="sk-badge">${layoutSummary(v)}</span>
          ${preset ? html`<button type="button" class="sk-btn" @click=${() => this.#reset()}>Use block defaults</button>` : nothing}
        </div>
        ${optionGrid({
          label: "Content width",
          help: "How wide the content inside this block is. The background still spans the section.",
          value: width ?? null,
          inherit: { label: "Default", detail: "block's own", visual: widthBar(55) },
          options: WIDTHS.map((w) => ({ value: w.id, label: w.label, visual: widthBar(Math.max(18, w.width)) })),
          layout: "tiles",
          onChange: (value) => this.#set("containerWidth", value),
        })}
        ${optionGrid({
          label: "Text alignment",
          help: "Headings set to Follow section and body text line up this way.",
          value: preset ? v.textAlignment ?? null : null,
          inherit: { label: "Default", detail: "as designed", visual: textGlyph("auto") },
          options: TEXT_ALIGN.map((a) => ({ value: a.value, label: a.label, visual: textGlyph(a.value) })),
          layout: "tiles",
          onChange: (value) => this.#set("textAlignment", value),
        })}
        ${optionGrid({
          label: "Vertical alignment",
          help: "Where content sits in a tall block, or how columns of different heights line up.",
          value: preset ? v.contentAlignment ?? null : null,
          inherit: { label: "Default", detail: "as designed", visual: boxGlyph("auto") },
          options: VERTICAL_ALIGN.map((a) => ({ value: a.value, label: a.label, visual: boxGlyph(a.value) })),
          layout: "tiles",
          onChange: (value) => this.#set("contentAlignment", value),
        })}
      </fieldset>
    `;
  }

  static override styles = [
    editorStyles,
    controlStyles,
    css`
      .lp { border: 0; padding: 0; margin: 0; min-width: 0; }
      .vc-options--tiles { grid-template-columns: repeat(auto-fill, minmax(76px, 1fr)); }
      .lp-width { display: block; width: 44px; height: 22px; border-radius: 4px; position: relative;
        background: repeating-linear-gradient(90deg, transparent 0 3px, color-mix(in srgb, currentColor 10%, transparent) 3px 4px);
        box-shadow: inset 0 0 0 1px color-mix(in srgb, currentColor 25%, transparent); }
      .lp-width i { position: absolute; inset-block: 5px; left: 50%; transform: translateX(-50%); border-radius: 2px; background: currentColor; opacity: .75; }
      .lp-text { display: grid; gap: 3px; width: 24px; height: 22px; align-content: center; }
      .lp-text i { display: block; height: 2px; border-radius: 1px; background: currentColor; }
      .lp-text i:nth-child(2) { width: 60%; }
      .lp-text i:nth-child(3) { width: 80%; }
      .lp-text--center { justify-items: center; }
      .lp-text--end { justify-items: end; }
      .lp-text--auto { opacity: .55; }
      .lp-box { display: flex; flex-direction: column; width: 20px; height: 22px; padding: 2px; box-sizing: border-box;
        border: 1.5px solid currentColor; border-radius: 3px; opacity: .85; }
      .lp-box i { display: block; height: 5px; border-radius: 1px; background: currentColor; }
      .lp-box--center { justify-content: center; }
      .lp-box--end { justify-content: flex-end; }
      .lp-box--stretch i { flex: 1; opacity: .45; }
      .lp-box--auto { opacity: .5; }
    `,
  ];
}

export default UmbfySkLayoutPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-layout-picker": UmbfySkLayoutPickerElement;
  }
}
