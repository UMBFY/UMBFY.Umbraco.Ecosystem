import { css, html, nothing, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";

/**
 * Visual controls shared by the design editors: every choice is something you can see (a tile, a swatch, a
 * specimen or a slider with labelled stops) instead of a drop-down list. They are render helpers, not custom
 * elements: they render into the host's shadow root, so the host's own visual styles (shape, spacing and
 * colour previews) apply inside them, and the host keeps any state (search text, an open region).
 *
 * Single-choice controls are ARIA radio groups: one tab stop, arrow keys move and select, Home / End jump.
 * Hosts add `controlStyles` to their static styles.
 */

type Visual = TemplateResult | typeof nothing | string;

export interface VisualOption {
  value: string;
  label: string;
  /** A small picture of the choice (shape, spacing, specimen…). */
  visual?: Visual;
  /** One line under the label (cards layout). */
  help?: string;
  /** Spoken label when the visible label is not enough. */
  ariaLabel?: string;
}

/** The "inherit" choice: clears the value so the theme default applies, and says what that default is. */
export interface InheritChoice {
  label?: string;
  detail: string;
  visual?: Visual;
}

/** Arrow-key / Home / End navigation of a radio group; moving also selects (WAI-ARIA radio pattern). */
export function onRadioKeys(event: KeyboardEvent): void {
  const keys = ["ArrowRight", "ArrowDown", "ArrowLeft", "ArrowUp", "Home", "End"];
  if (!keys.includes(event.key)) return;
  const group = event.currentTarget as HTMLElement;
  const radios = [...group.querySelectorAll<HTMLElement>('[role="radio"]:not([aria-disabled="true"])')];
  if (radios.length === 0) return;
  const current = radios.indexOf(event.target as HTMLElement);
  const next =
    event.key === "Home" ? 0
    : event.key === "End" ? radios.length - 1
    : event.key === "ArrowRight" || event.key === "ArrowDown" ? (current + 1) % radios.length
    : (current - 1 + radios.length) % radios.length;
  event.preventDefault();
  radios[next].click();
  radios[next].focus();
}

const radio = (
  checked: boolean,
  focusable: boolean,
  select: () => void,
  body: TemplateResult,
  cls: string,
  ariaLabel?: string,
  title?: string,
) => html`<button type="button" role="radio" class=${cls} aria-checked=${checked ? "true" : "false"}
    tabindex=${focusable ? "0" : "-1"} aria-label=${ariaLabel ?? nothing} title=${title ?? nothing}
    @click=${select}>${body}</button>`;

/** Which option holds the tab stop: the selected one, else the first. */
const tabStop = (values: ReadonlyArray<string | null>, value: string | null) =>
  values.includes(value) ? value : values[0];

export interface OptionGridConfig {
  label: string;
  help?: string;
  value: string | null | undefined;
  options: ReadonlyArray<VisualOption>;
  onChange: (value: string | null) => void;
  /** Adds a first "Default" tile that clears the value. */
  inherit?: InheritChoice;
  /** tiles: picture over label; pills: compact text chips; cards: wide rows with help; list: one per row. */
  layout?: "tiles" | "pills" | "cards" | "list";
  /** Hide the visible label (the group keeps it for screen readers). */
  hideLabel?: boolean;
}

/** One choice out of a few, each shown as a picture (or a chip when there is nothing to draw). */
export function optionGrid(c: OptionGridConfig): TemplateResult {
  const value = c.value ?? null;
  const layout = c.layout ?? (c.options.every((o) => !o.visual || o.visual === nothing) ? "pills" : "tiles");
  const stop = tabStop([...(c.inherit ? [null] : []), ...c.options.map((o) => o.value)], value);
  const known = value === null || c.options.some((o) => o.value === value);
  return html`<div class="vc-field">
    <span class=${c.hideLabel ? "vc-visually-hidden" : "vc-label"}>${c.label}</span>
    ${c.help ? html`<span class="vc-help">${c.help}</span>` : nothing}
    <div class="vc-options vc-options--${layout}" role="radiogroup" aria-label=${c.label} @keydown=${onRadioKeys}>
      ${c.inherit
        ? radio(value === null, stop === null, () => c.onChange(null), html`
            ${c.inherit.visual ? html`<span class="vc-visual" aria-hidden="true">${c.inherit.visual}</span>` : html`<span class="vc-default-mark" aria-hidden="true">↺</span>`}
            <span class="vc-option-label">${c.inherit.label ?? "Default"}</span>
            <span class="vc-option-help">${c.inherit.detail}</span>`,
          "vc-option vc-option--default", `${c.inherit.label ?? "Default"}: ${c.inherit.detail}`)
        : nothing}
      ${c.options.map((o) => radio(o.value === value, stop === o.value, () => c.onChange(o.value), html`
          ${o.visual && o.visual !== nothing ? html`<span class="vc-visual" aria-hidden="true">${o.visual}</span>` : nothing}
          <span class="vc-option-label">${o.label}</span>
          ${o.help ? html`<span class="vc-option-help">${o.help}</span>` : nothing}`,
        "vc-option", o.ariaLabel))}
      ${known ? nothing : radio(true, true, () => undefined, html`<span class="vc-option-label">Current: ${value}</span>`, "vc-option")}
    </div>
  </div>`;
}

// ------------------------------------------------------------------ swatches

export interface Swatch {
  value: string;
  label: string;
  /** What the tile is painted with (a colour, a gradient or a pattern keyword). */
  background: string;
  /** Text drawn on it ("Aa"); omitted for plain colour dots. */
  foreground?: string;
  /** Readability note, e.g. "AA 7.2:1" or "⚠ link". */
  badge?: string;
  /** Spoken description. */
  description?: string;
}

export interface SwatchGroup {
  title?: string;
  /** scheme: a surface with text on it; colour: a round colour dot. */
  kind: "scheme" | "colour";
  swatches: ReadonlyArray<Swatch>;
}

export interface SwatchPickerConfig {
  label: string;
  help?: string;
  value: string | null | undefined;
  groups: ReadonlyArray<SwatchGroup>;
  onChange: (value: string | null) => void;
  inherit?: InheritChoice & { background?: string; foreground?: string };
  /** Offer a free colour (stored as #RRGGBB). */
  custom?: boolean;
  /** Label for a value that is not in any group (an older theme may hold one). */
  describeUnknown?: (value: string) => string;
  hideLabel?: boolean;
}

const HEX = /^#[0-9a-f]{6}$/i;

/** A colour or colour-scheme choice drawn as swatches: what you pick is what the page gets. */
export function swatchPicker(c: SwatchPickerConfig): TemplateResult {
  const value = c.value ?? null;
  const all = c.groups.flatMap((g) => g.swatches.map((s) => s.value));
  const known = value === null || all.includes(value);
  const customValue = !known && value && /^#[0-9a-f]{3,8}$/i.test(value) ? value : null;
  const unknown = !known && !customValue ? value : null;
  const stop = tabStop([...(c.inherit ? [null] : []), ...all], known ? value : null) ;
  const tile = (s: Swatch, kind: SwatchGroup["kind"]) => radio(s.value === value, stop === s.value, () => c.onChange(s.value), html`
      <span class="vc-swatch-chip vc-swatch-chip--${kind} ${s.background === "transparent" ? "vc-checker" : ""}"
        style=${s.background === "transparent" ? "" : `background:${s.background};color:${s.foreground ?? "inherit"}`}
        aria-hidden="true">${kind === "scheme" ? "Aa" : nothing}</span>
      <span class="vc-option-label">${s.label}</span>
      ${s.badge ? html`<span class="vc-option-help">${s.badge}</span>` : nothing}`,
    `vc-swatch vc-swatch--${kind}`, s.description ?? s.label, s.description);
  return html`<div class="vc-field">
    <span class=${c.hideLabel ? "vc-visually-hidden" : "vc-label"}>${c.label}</span>
    ${c.help ? html`<span class="vc-help">${c.help}</span>` : nothing}
    <div class="vc-swatches" role="radiogroup" aria-label=${c.label} @keydown=${onRadioKeys}>
      ${c.inherit
        ? radio(value === null, stop === null, () => c.onChange(null), html`
            <span class="vc-swatch-chip vc-swatch-chip--scheme vc-swatch-chip--inherit"
              style=${c.inherit.background ? `background:${c.inherit.background};color:${c.inherit.foreground ?? "inherit"}` : ""}
              aria-hidden="true">${c.inherit.background ? "Aa" : "↺"}</span>
            <span class="vc-option-label">${c.inherit.label ?? "Default"}</span>
            <span class="vc-option-help">${c.inherit.detail}</span>`,
          "vc-swatch vc-swatch--scheme", `${c.inherit.label ?? "Default"}: ${c.inherit.detail}`)
        : nothing}
      ${c.groups.map((g) => html`
        ${g.title ? html`<span class="vc-swatch-group" role="presentation">${g.title}</span>` : nothing}
        ${g.swatches.map((s) => tile(s, g.kind))}`)}
      ${unknown
        ? radio(true, true, () => undefined, html`<span class="vc-swatch-chip vc-swatch-chip--colour" aria-hidden="true">?</span>
            <span class="vc-option-label">${c.describeUnknown?.(unknown) ?? unknown}</span>`, "vc-swatch vc-swatch--colour")
        : nothing}
      ${c.custom
        ? html`<label class="vc-swatch vc-swatch--colour vc-swatch--custom" aria-checked=${customValue ? "true" : "false"}>
            <span class="vc-swatch-chip vc-swatch-chip--colour vc-swatch-chip--picker" style=${customValue ? `background:${customValue}` : ""}>
              <input type="color" aria-label=${`${c.label}: custom colour`} .value=${customValue && HEX.test(customValue) ? customValue : "#2563eb"}
                @change=${(e: Event) => c.onChange((e.target as HTMLInputElement).value.toUpperCase())} />
            </span>
            <span class="vc-option-label">${customValue ? customValue.toUpperCase() : "Custom…"}</span>
          </label>`
        : nothing}
    </div>
  </div>`;
}

// ------------------------------------------------------------------ specimens

export interface Specimen {
  value: string;
  label: string;
  /** CSS font-family of the sample. */
  family: string;
  group: string;
  badge?: string;
}

export interface SpecimenPickerConfig {
  label: string;
  value: string;
  items: ReadonlyArray<Specimen>;
  sample: string;
  search: string;
  onSearch: (text: string) => void;
  filters: ReadonlyArray<{ value: string; label: string }>;
  filter: string;
  onFilter: (value: string) => void;
  onChange: (value: string) => void;
}

/** A searchable list where every option is drawn in itself (fonts). */
export function specimenPicker(c: SpecimenPickerConfig): TemplateResult {
  const q = c.search.trim().toLocaleLowerCase();
  const items = c.items.filter((i) => (c.filter === "all" || i.group === c.filter || i.value === c.value)
    && (!q || i.label.toLocaleLowerCase().includes(q) || i.value === c.value));
  const stop = tabStop(items.map((i) => i.value), c.value);
  return html`<div class="vc-field vc-specimens">
    <span class="vc-label">${c.label}</span>
    <div class="vc-specimen-tools">
      <input type="search" class="vc-search" placeholder="Search fonts" aria-label=${`Search ${c.label.toLocaleLowerCase()}`}
        .value=${c.search} @input=${(e: Event) => c.onSearch((e.target as HTMLInputElement).value)} />
      <div class="vc-chips" role="group" aria-label="Font type">
        ${c.filters.map((f) => html`<button type="button" class="vc-chip" aria-pressed=${c.filter === f.value ? "true" : "false"}
          @click=${() => c.onFilter(f.value)}>${f.label}</button>`)}
      </div>
    </div>
    <div class="vc-specimen-list" role="radiogroup" aria-label=${c.label} @keydown=${onRadioKeys}>
      ${items.map((i) => radio(i.value === c.value, stop === i.value, () => c.onChange(i.value), html`
          <span class="vc-specimen-name">${i.label}${i.badge ? html` <span class="vc-badge">${i.badge}</span>` : nothing}</span>
          <span class="vc-specimen-sample" style=${`font-family:${i.family}`}>${c.sample}</span>`,
        "vc-specimen", i.label))}
      ${items.length === 0 ? html`<p class="vc-help" role="status">No font matches “${c.search}”.</p>` : nothing}
    </div>
  </div>`;
}

const loadedSpecimens = new Set<string>();

/**
 * Loads Google fonts so their specimens render in them: one stylesheet, only the glyphs of the samples
 * (`text=`), added to the document (fonts declared inside a shadow root are not used by the browser).
 */
export function loadFontSpecimens(families: ReadonlyArray<string>, text: string, doc: Document = document): void {
  const missing = families.filter((f) => !loadedSpecimens.has(f));
  if (missing.length === 0) return;
  missing.forEach((f) => loadedSpecimens.add(f));
  const glyphs = [...new Set(text)].join("");
  const link = doc.createElement("link");
  link.rel = "stylesheet";
  link.dataset.umbfySpecimens = "";
  link.href = "https://fonts.googleapis.com/css2?"
    + missing.map((f) => `family=${encodeURIComponent(f).replace(/%20/g, "+")}:wght@400;700`).join("&")
    + `&text=${encodeURIComponent(glyphs)}&display=swap`;
  doc.head.append(link);
}

// ------------------------------------------------------------------ slider

export interface StopSliderConfig {
  label: string;
  help?: string;
  value: number;
  min: number;
  max: number;
  step?: number;
  /** Labelled detents under the track; clicking one sets it. */
  stops: ReadonlyArray<{ value: number; label: string }>;
  format: (value: number) => string;
  onInput: (value: number) => void;
  /** Optional live preview drawn beside the slider. */
  preview?: Visual;
}

/** A slider with labelled stops and the current value spelled out. */
export function stopSlider(c: StopSliderConfig): TemplateResult {
  const pct = (v: number) => ((v - c.min) / (c.max - c.min)) * 100;
  return html`<div class="vc-field vc-slider">
    <span class="vc-label">${c.label} <output class="vc-slider-value">${c.format(c.value)}</output></span>
    ${c.help ? html`<span class="vc-help">${c.help}</span>` : nothing}
    <div class="vc-slider-row">
      <div class="vc-slider-track">
        <input type="range" min=${c.min} max=${c.max} step=${c.step ?? 1} .value=${String(c.value)}
          aria-label=${c.label} aria-valuetext=${c.format(c.value)}
          @input=${(e: Event) => c.onInput(Number((e.target as HTMLInputElement).value))} />
        <div class="vc-stops">
          ${c.stops.map((s) => html`<button type="button" class="vc-stop" style=${`left:${pct(s.value)}%`}
            aria-pressed=${s.value === c.value ? "true" : "false"} aria-label=${`${c.label}: ${s.label}`}
            @click=${() => c.onInput(s.value)}>${s.label}</button>`)}
        </div>
      </div>
      ${c.preview && c.preview !== nothing ? html`<div class="vc-slider-preview" aria-hidden="true">${c.preview}</div>` : nothing}
    </div>
  </div>`;
}

// ------------------------------------------------------------------ angle dial

export interface AngleDialConfig {
  label: string;
  help?: string;
  /** Degrees, 0-360. CSS gradient convention: 0 points up, 90 points right. */
  value: number;
  /** Degrees per arrow key and per detent snap. */
  step?: number;
  /** What the angle is applied to, drawn inside the dial (a gradient, usually). */
  preview?: string;
  onInput: (value: number) => void;
}

/** The eight compass angles a person actually reaches for. */
const DIAL_DETENTS = [0, 45, 90, 135, 180, 225, 270, 315];

const wrap360 = (value: number): number => ((Math.round(value) % 360) + 360) % 360;

/**
 * A dial for an angle: drag the handle, click a detent, or use the arrow keys. The dial itself carries the
 * preview, so the person sees the gradient turn under the handle rather than reading a number and imagining
 * it. It is a slider to assistive technology — role, min, max, value and a spoken value in degrees — and
 * every angle it can reach by dragging is reachable from the keyboard.
 */
export function angleDial(c: AngleDialConfig): TemplateResult {
  const step = c.step ?? 5;
  const value = wrap360(c.value);
  const set = (next: number) => c.onInput(wrap360(next));

  // Screen coordinates to degrees, in the same convention as CSS gradients: up is 0, clockwise.
  const fromPointer = (host: HTMLElement, event: PointerEvent) => {
    const box = host.getBoundingClientRect();
    const dx = event.clientX - (box.left + box.width / 2);
    const dy = event.clientY - (box.top + box.height / 2);
    set(Math.round((Math.atan2(dx, -dy) * 180) / Math.PI / step) * step);
  };

  const drag = (event: PointerEvent) => {
    const host = event.currentTarget as HTMLElement;
    host.setPointerCapture(event.pointerId);
    fromPointer(host, event);
    const move = (e: PointerEvent) => fromPointer(host, e);
    const stop = () => {
      host.removeEventListener("pointermove", move);
      host.removeEventListener("pointerup", stop);
      host.removeEventListener("pointercancel", stop);
    };
    host.addEventListener("pointermove", move);
    host.addEventListener("pointerup", stop);
    host.addEventListener("pointercancel", stop);
  };

  const keys = (event: KeyboardEvent) => {
    const by: Record<string, number> = { ArrowRight: step, ArrowUp: step, ArrowLeft: -step, ArrowDown: -step };
    if (event.key in by) {
      event.preventDefault();
      set(value + by[event.key]);
      return;
    }

    if (event.key === "Home") {
      event.preventDefault();
      set(0);
    } else if (event.key === "PageUp" || event.key === "PageDown") {
      event.preventDefault();
      set(value + (event.key === "PageUp" ? 45 : -45));
    }
  };

  return html`<div class="vc-field vc-dial-field">
    <span class="vc-label">${c.label} <output class="vc-slider-value">${value}°</output></span>
    ${c.help ? html`<span class="vc-help">${c.help}</span>` : nothing}
    <div class="vc-dial-row">
      <div class="vc-dial" role="slider" tabindex="0"
        aria-label=${c.label} aria-valuemin="0" aria-valuemax="360" aria-valuenow=${value} aria-valuetext=${`${value} degrees`}
        style=${`--vc-angle:${value}deg;${c.preview ? `--vc-dial-face:${c.preview}` : ""}`}
        @pointerdown=${drag} @keydown=${keys}>
        <span class="vc-dial-face" aria-hidden="true"></span>
        <span class="vc-dial-needle" aria-hidden="true"></span>
        <span class="vc-dial-handle" aria-hidden="true"></span>
      </div>
      <div class="vc-dial-detents">
        ${DIAL_DETENTS.map((d) => html`<button type="button" class="vc-dial-detent"
          aria-pressed=${d === value ? "true" : "false"} aria-label=${`${c.label}: ${d} degrees`}
          @click=${() => set(d)}>${d}°</button>`)}
      </div>
    </div>
  </div>`;
}

// ------------------------------------------------------------------ segmented

/** Two to four short, mutually exclusive choices in one row (e.g. Solid | Gradient). */
export function segmented(label: string, value: string, options: ReadonlyArray<{ value: string; label: string }>, onChange: (value: string) => void): TemplateResult {
  const stop = tabStop(options.map((o) => o.value), value);
  return html`<div class="vc-segmented" role="radiogroup" aria-label=${label} @keydown=${onRadioKeys}>
    ${options.map((o) => radio(o.value === value, stop === o.value, () => onChange(o.value), html`${o.label}`, "vc-segment"))}
  </div>`;
}

export const controlStyles = css`
  .vc-field { display: flex; flex-direction: column; gap: 6px; margin-bottom: 14px; min-width: 0; }
  .vc-label { font-weight: 600; font-size: 13px; display: flex; align-items: baseline; gap: 8px; }
  .vc-help, .vc-option-help { color: var(--uui-color-text-alt); font-size: 12px; line-height: 1.45; }
  .vc-visually-hidden { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
  .vc-options { display: grid; grid-template-columns: repeat(auto-fill, minmax(64px, 1fr)); gap: 6px; }
  .vc-options--pills { display: flex; flex-wrap: wrap; }
  .vc-options--cards { grid-template-columns: repeat(auto-fill, minmax(150px, 1fr)); }
  .vc-options--list { grid-template-columns: 1fr; }
  .vc-option, .vc-swatch, .vc-specimen, .vc-segment, .vc-chip, .vc-stop {
    font: inherit; color: inherit; cursor: pointer; background: var(--uui-color-surface);
    border: 1px solid var(--uui-color-border); border-radius: 8px;
  }
  .vc-option {
    display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 5px;
    padding: 8px 4px; font-size: 11.5px; text-align: center; min-width: 0;
  }
  .vc-options--pills .vc-option { flex-direction: row; gap: 4px; padding: 7px 12px; font-size: 12.5px; }
  .vc-options--pills .vc-option-help::before { content: "· "; }
  .vc-options--cards .vc-option, .vc-options--list .vc-option { align-items: flex-start; text-align: left; padding: 10px 12px; }
  .vc-options--list { gap: 3px; }
  .vc-options--list .vc-option { flex-direction: row; align-items: center; justify-content: flex-start; gap: 12px; padding: 4px 10px; min-height: 34px; }
  .vc-options--list .vc-visual > * { min-width: 2.6rem; }
  .vc-option-label { font-weight: 600; overflow-wrap: anywhere; }
  .vc-option--default { color: var(--uui-color-text-alt); }
  .vc-option--default .vc-option-help { font-size: 10.5px; line-height: 1.2; }
  .vc-default-mark { font-size: 16px; line-height: 22px; }
  .vc-options--pills .vc-default-mark { font-size: 13px; line-height: 1; }
  .vc-visual { display: contents; }
  :is(.vc-option, .vc-swatch, .vc-specimen, .vc-segment, .vc-chip, .vc-stop):hover { border-color: var(--uui-color-border-emphasis); }
  :is(.vc-option, .vc-swatch, .vc-specimen, .vc-segment)[aria-checked="true"], :is(.vc-chip, .vc-stop)[aria-pressed="true"] {
    border-color: var(--uui-color-selected); box-shadow: inset 0 0 0 1px var(--uui-color-selected);
    background: color-mix(in srgb, var(--uui-color-selected) 7%, var(--uui-color-surface));
  }
  :is(.vc-option, .vc-swatch, .vc-specimen, .vc-segment, .vc-chip, .vc-stop, .vc-search):focus-visible,
  .vc-swatch--custom:focus-within { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
  fieldset:disabled :is(.vc-option, .vc-swatch, .vc-specimen, .vc-segment, .vc-chip, .vc-stop) { cursor: not-allowed; }

  .vc-swatches { display: grid; grid-template-columns: repeat(auto-fill, minmax(78px, 1fr)); gap: 6px; }
  .vc-swatch .vc-option-label { overflow-wrap: normal; }
  .vc-swatch-group { grid-column: 1 / -1; font-size: 10.5px; font-weight: 700; text-transform: uppercase; letter-spacing: .06em; color: var(--uui-color-text-alt); margin-top: 4px; }
  .vc-swatch { display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 6px 4px; font-size: 11px; text-align: center; min-width: 0; }
  .vc-swatch-chip {
    display: grid; place-items: center; width: 100%; height: 34px; border-radius: 6px; font-weight: 700; font-size: 14px;
    box-shadow: inset 0 0 0 1px color-mix(in srgb, #000 12%, transparent); box-sizing: border-box;
  }
  .vc-swatch-chip--colour { width: 28px; height: 28px; border-radius: 50%; font-size: 12px; }
  .vc-swatch-chip--inherit:not([style*="background"]) { background: var(--uui-color-surface-alt); color: var(--uui-color-text-alt); }
  .vc-checker { background: repeating-conic-gradient(#d4d4d8 0% 25%, #fff 0% 50%) 50% / 12px 12px; color: #111; }
  .vc-swatch-chip--picker { position: relative; overflow: hidden; background: conic-gradient(red, yellow, lime, aqua, blue, magenta, red); }
  .vc-swatch-chip--picker input { position: absolute; inset: 0; width: 100%; height: 100%; opacity: 0; cursor: pointer; border: 0; padding: 0; }
  .vc-swatch--custom[aria-checked="true"] { border-color: var(--uui-color-selected); box-shadow: inset 0 0 0 1px var(--uui-color-selected); }

  .vc-specimen-tools { display: grid; gap: 6px; }
  .vc-search { font: inherit; font-size: 12.5px; padding: 7px 9px; border: 1px solid var(--uui-color-border); border-radius: 6px; background: var(--uui-color-surface); color: inherit; min-width: 0; }
  .vc-chips { display: flex; flex-wrap: wrap; gap: 4px; }
  .vc-chip { padding: 4px 10px; font-size: 12px; border-radius: 999px; }
  .vc-specimen-list { display: grid; gap: 4px; max-height: 300px; overflow-y: auto; padding: 2px; }
  .vc-specimen { display: grid; gap: 2px; text-align: left; padding: 8px 10px; }
  .vc-specimen-name { font-size: 11px; color: var(--uui-color-text-alt); }
  .vc-specimen-sample { font-size: 19px; line-height: 1.25; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .vc-badge { font-size: 10px; padding: 1px 5px; border-radius: 4px; background: var(--uui-color-surface-alt); }

  .vc-slider-value { font-weight: 400; color: var(--uui-color-text-alt); font-variant-numeric: tabular-nums; }
  .vc-slider-row { display: flex; gap: 14px; align-items: center; }
  .vc-dial-row { display: flex; align-items: center; gap: 14px; flex-wrap: wrap; }
  .vc-dial {
    position: relative; width: 84px; height: 84px; border-radius: 50%; flex: 0 0 auto; cursor: grab;
    border: 1px solid var(--uui-color-border); background: var(--uui-color-surface-alt); touch-action: none;
  }
  .vc-dial:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
  .vc-dial:active { cursor: grabbing; }
  .vc-dial-face {
    position: absolute; inset: 8px; border-radius: 50%; background: var(--vc-dial-face, var(--uui-color-surface));
    box-shadow: inset 0 0 0 1px rgba(0,0,0,.08);
  }
  .vc-dial-needle {
    position: absolute; left: 50%; top: 50%; width: 2px; height: 34px; margin-left: -1px; border-radius: 2px;
    background: var(--uui-color-text); transform-origin: 50% 100%; transform: translateY(-100%) rotate(var(--vc-angle));
  }
  .vc-dial-handle {
    position: absolute; left: 50%; top: 50%; width: 10px; height: 10px; margin: -5px; border-radius: 50%;
    background: var(--uui-color-selected); border: 2px solid var(--uui-color-surface);
    transform: rotate(var(--vc-angle)) translateY(-34px);
  }
  .vc-dial-detents { display: grid; grid-template-columns: repeat(4, auto); gap: 4px; }
  .vc-dial-detent {
    font: inherit; font-size: 11px; padding: 2px 6px; border-radius: 10px; cursor: pointer;
    border: 1px solid var(--uui-color-border); background: var(--uui-color-surface); color: inherit;
  }
  .vc-dial-detent[aria-pressed="true"] { border-color: var(--uui-color-selected); background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); }
  @media (prefers-reduced-motion: no-preference) { .vc-dial-needle, .vc-dial-handle { transition: transform 90ms ease-out; } }
  .vc-slider-track { flex: 1; min-width: 0; padding: 0 12px 26px; position: relative; }
  .vc-slider-track input { width: 100%; margin: 0; accent-color: var(--uui-color-selected); }
  .vc-stops { position: absolute; left: 20px; right: 20px; bottom: 0; height: 22px; }
  .vc-stop { position: absolute; transform: translateX(-50%); padding: 1px 6px; font-size: 10.5px; border-radius: 5px; white-space: nowrap; }
  .vc-slider-preview { flex: none; display: grid; place-items: center; min-width: 56px; }

  .vc-segmented { display: inline-flex; padding: 3px; gap: 2px; border: 1px solid var(--uui-color-border); border-radius: 9px; background: var(--uui-color-surface-alt); }
  .vc-segment { border-color: transparent; padding: 5px 12px; font-size: 12.5px; font-weight: 600; background: transparent; }
  .vc-segment[aria-checked="true"] { background: var(--uui-color-surface); box-shadow: 0 1px 2px rgba(0,0,0,.08); border-color: transparent; }
  @media (prefers-reduced-motion: no-preference) {
    .vc-option, .vc-swatch, .vc-specimen { transition: border-color .12s, box-shadow .12s; }
  }
`;
