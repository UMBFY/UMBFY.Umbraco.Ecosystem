import { css, html, nothing } from "@umbraco-cms/backoffice/external/lit";

interface ColourValueRowConfig {
  value: string;
  shown?: string;
  readonly: boolean;
  placeholder: string;
  label?: string;
  invalid?: boolean;
  clearable?: boolean;
  commitOnEnter?: boolean;
  onPick: (value: string) => void;
  onText: (event: Event) => void;
  onClear: () => void;
  /** Shown when the colour is not the design's or palette's own any more. */
  reset?: { title: string; onReset: () => void };
}

/** The same editable colour swatch, HEX field and Clear button used by Heading colour. */
export function colourValueRow(c: ColourValueRowConfig) {
  return html`
    <div class="row">
      <label class="swatch ${c.shown ? "" : "empty"}" style=${c.shown ? `--c:${c.shown}` : ""}>
        <input type="color" aria-label=${c.label ? `${c.label}: custom colour` : "Pick colour"}
          .value=${c.shown ?? "#ffffff"} ?disabled=${c.readonly}
          @input=${(e: Event) => c.onPick((e.target as HTMLInputElement).value)} />
      </label>
      <input class="hex" type="text" spellcheck="false" aria-label=${c.label ? `${c.label} HEX` : "Colour HEX"}
        aria-invalid=${c.invalid ? "true" : "false"} placeholder=${c.placeholder}
        .value=${c.value} ?disabled=${c.readonly} @change=${c.onText}
        @keydown=${(e: KeyboardEvent) => {
          if (c.commitOnEnter && e.key === "Enter") {
            e.preventDefault();
            c.onText(e);
          }
        }} />
      ${(c.clearable ?? c.value.length > 0)
        ? html`<button type="button" class="clear" ?disabled=${c.readonly} @click=${c.onClear}>Clear</button>`
        : nothing}
      ${c.reset
        ? html`<button type="button" class="clear reset" title=${c.reset.title} aria-label=${c.reset.title} ?disabled=${c.readonly} @click=${c.reset.onReset}>Reset</button>`
        : nothing}
    </div>
  `;
}

export interface ColourDot {
  value: string;
  colour: string;
  label: string;
  description?: string;
}

/** Compact, selectable swatches from Heading colour. A labelled mode is useful for numbered shades. */
export function colourDots(swatches: ReadonlyArray<ColourDot>, value: string | null, select: (value: string) => void,
  readonly: boolean, label?: string, visibleLabels = false) {
  return html`<div class="dots" role="group" aria-label=${label ?? "Colour choices"}>
    ${swatches.map((swatch) => {
      const button = html`<button type="button" class="pick ${value === swatch.value ? "on" : ""}"
        title=${swatch.description ?? `${swatch.label} · ${swatch.colour}`}
        aria-label=${swatch.description ?? `${swatch.label} ${swatch.colour}`}
        aria-pressed=${value === swatch.value ? "true" : "false"} ?disabled=${readonly}
        style=${`--c:${swatch.colour}`} @click=${() => select(swatch.value)}></button>`;
      return visibleLabels ? html`<span class="labelled-dot">${button}<span>${swatch.label}</span></span>` : button;
    })}
  </div>`;
}

export const colourFieldStyles = css`
      :host {
        display: block;
      }
      .row {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3, 9px);
      }
      .swatch {
        position: relative;
        width: 38px;
        height: 38px;
        border-radius: 6px;
        border: 1px solid var(--uui-color-border, #d8d7d9);
        background: var(--c, transparent);
        cursor: pointer;
        flex: 0 0 auto;
      }
      .swatch.empty {
        background-image: linear-gradient(45deg, #e9e9eb 25%, transparent 25%),
          linear-gradient(-45deg, #e9e9eb 25%, transparent 25%),
          linear-gradient(45deg, transparent 75%, #e9e9eb 75%),
          linear-gradient(-45deg, transparent 75%, #e9e9eb 75%);
        background-size: 10px 10px;
        background-position: 0 0, 0 5px, 5px -5px, -5px 0;
      }
      .swatch input {
        position: absolute;
        inset: 0;
        opacity: 0;
        width: 100%;
        height: 100%;
        cursor: pointer;
      }
      .hex {
        flex: 1 1 auto;
        min-width: 0;
        max-width: 22rem;
        height: 38px;
        padding: 0 var(--uui-size-space-3, 9px);
        border: 1px solid var(--uui-color-border, #d8d7d9);
        border-radius: 4px;
        font: inherit;
        font-variant-numeric: tabular-nums;
      }
      .hex:focus-visible,
      .swatch:focus-within {
        outline: 2px solid var(--uui-color-focus, #3879ff);
        outline-offset: 1px;
      }
      .clear {
        height: 38px;
        padding: 0 var(--uui-size-space-3, 9px);
        border: 1px solid var(--uui-color-border, #d8d7d9);
        border-radius: 4px;
        background: var(--uui-color-surface, #fff);
        cursor: pointer;
      }
      .note {
        margin: var(--uui-size-space-2, 6px) 0 0;
        color: var(--uui-color-text-alt, #68676b);
        font-size: var(--uui-type-small-size, 12px);
      }
      .chips {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2, 6px);
        margin-top: var(--uui-size-space-3, 9px);
      }
      .chip {
        display: inline-flex;
        align-items: center;
        gap: 6px;
        padding: 4px 10px;
        border: 1px solid var(--uui-color-border, #d8d7d9);
        border-radius: 999px;
        background: var(--uui-color-surface, #fff);
        cursor: pointer;
        font: inherit;
      }
      .chip.on {
        border-color: var(--uui-color-selected, #3544b1);
        box-shadow: inset 0 0 0 1px var(--uui-color-selected, #3544b1);
      }
      .dot {
        width: 12px;
        height: 12px;
        border-radius: 50%;
        border: 1px solid var(--uui-color-border, #d8d7d9);
        background: var(--c);
      }
      .suggestions {
        margin-top: var(--uui-size-space-3, 9px);
      }
      .caption {
        display: block;
        color: var(--uui-color-text-alt, #68676b);
        font-size: var(--uui-type-small-size, 12px);
        margin-bottom: var(--uui-size-space-2, 6px);
      }
      .dots {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2, 6px);
      }
      .pick {
        width: 26px;
        height: 26px;
        padding: 0;
        border-radius: 6px;
        border: 1px solid var(--uui-color-border, #d8d7d9);
        background: var(--c);
        cursor: pointer;
      }
      .pick.on {
        box-shadow: 0 0 0 2px var(--uui-color-selected, #3544b1);
      }
      .pick:focus-visible,
      .chip:focus-visible,
      .clear:focus-visible {
        outline: 2px solid var(--uui-color-focus, #3879ff);
        outline-offset: 2px;
      }
      :host([readonly]) .swatch,
      :host([readonly]) .pick,
      :host([readonly]) .chip {
        cursor: default;
        opacity: 0.7;
      }

      .hex[aria-invalid="true"] { border-color: var(--uui-color-danger); }
      .labelled-dot { display: inline-grid; justify-items: center; gap: 3px; font-size: 10px; min-width: 28px; }
    `;
