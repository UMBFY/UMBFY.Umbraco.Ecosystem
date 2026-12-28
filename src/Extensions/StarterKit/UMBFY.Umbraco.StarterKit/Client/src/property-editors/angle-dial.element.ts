import { css, customElement, html, property, state, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { angleDial, controlStyles } from "../shared/visual-controls.js";

/** Degrees from a raw property value (number or numeric text); undefined when empty or not a number. */
export function readAngle(raw: unknown): number | undefined {
  const n = typeof raw === "number" ? raw : typeof raw === "string" && raw.trim() ? Number(raw) : NaN;
  return Number.isFinite(n) ? ((Math.round(n) % 360) + 360) % 360 : undefined;
}

/**
 * UMBFY Angle Dial (0.105) for Umbraco.Integer: the angle of a gradient, turned rather than typed. The dial
 * draws the gradient it is turning, so the direction is seen instead of imagined, and it stores the same
 * whole number the number box stored, so no stored value changes meaning.
 *
 * Empty means "follow the theme", as it did before: the dial shows the fallback and only writes a number
 * once the editor turns it. Clearing is a button, because a dial cannot be dragged back to nothing.
 */
@customElement("umbfy-sk-angle-dial")
export class UmbfySkAngleDialElement extends UmbLitElement {
  #value?: number;
  @state() private _fallback = 135;

  @property({ attribute: false })
  public set value(raw: unknown) {
    this.#value = readAngle(raw);
  }

  public get value(): number | undefined {
    return this.#value;
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._fallback = readAngle(config?.getValueByAlias<unknown>("default")) ?? 135;
  }

  #set(next: number | undefined) {
    this.#value = next;
    this.dispatchEvent(new UmbChangeEvent());
    this.requestUpdate();
  }

  override render(): TemplateResult {
    const shown = this.#value ?? this._fallback;
    return html`
      <div class="sk-dial">
        ${angleDial({
          label: "",
          value: shown,
          step: 5,
          preview: `linear-gradient(${shown}deg, var(--uui-color-surface-alt), var(--uui-color-default))`,
          onInput: (v) => this.#set(v),
        })}
        <div class="sk-side">
          <span class="sk-reading">${shown}&deg;${this.#value === undefined ? html`<em> (from the theme)</em>` : ""}</span>
          ${this.#value === undefined
            ? ""
            : html`<button type="button" class="sk-clear" @click=${() => this.#set(undefined)}>Follow the theme</button>`}
        </div>
      </div>
    `;
  }

  static override styles = [
    // The dial's face, needle, handle and detents are drawn by the shared control styles; without them the
    // detents fall back to bare browser buttons and nothing shows the direction being set.
    controlStyles,
    css`
      .sk-dial { display: flex; align-items: center; gap: var(--uui-size-space-4); }
      .sk-side { display: grid; gap: var(--uui-size-space-1); }
      .sk-reading { font-size: var(--uui-type-small-size); }
      .sk-reading em { color: var(--uui-color-text-alt); font-style: normal; }
      .sk-clear {
        background: none; border: 0; padding: 0; cursor: pointer; text-align: left;
        color: var(--uui-color-interactive-emphasis); font-size: var(--uui-type-small-size); text-decoration: underline;
      }
    `,
  ];
}

export default UmbfySkAngleDialElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-angle-dial": UmbfySkAngleDialElement;
  }
}
