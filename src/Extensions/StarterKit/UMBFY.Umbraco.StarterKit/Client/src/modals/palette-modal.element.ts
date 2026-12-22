import { css, html, customElement, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { THEME_COLOUR_FIELDS, asHex } from "../shared/theme-swatches.js";
import { MAX_NAME, cleanValues, paletteChecks } from "../shared/palette-library.js";
import type { PaletteModalAction, PaletteModalData, PaletteModalValue } from "./palette-modal.token.js";

/** The palette's colours in the groups an editor thinks in, with what an empty field does. */
const GROUPS: { title: string; fields: { alias: string; help: string; optional?: boolean }[] }[] = [
  {
    title: "Brand",
    fields: [
      { alias: "colorPrimary", help: "Buttons, links and accents." },
      { alias: "colorPrimaryHover", help: "Empty derives it from the primary.", optional: true },
      { alias: "colorSecondary", help: "A second brand colour.", optional: true },
      { alias: "colorAccent", help: "Highlights and badges.", optional: true },
    ],
  },
  {
    title: "Text",
    fields: [
      { alias: "colorHeading", help: "Empty uses the body text colour.", optional: true },
      { alias: "colorText", help: "Empty derives a readable colour from the page.", optional: true },
      { alias: "colorLinkHover", help: "Empty derives it from the primary.", optional: true },
    ],
  },
  {
    title: "Page and sections",
    fields: [
      { alias: "colorBackground", help: "Behind every page." },
      { alias: "colorDark", help: "Dark sections and the dark colour scheme.", optional: true },
    ],
  },
];

const LABEL = Object.fromEntries(THEME_COLOUR_FIELDS) as Record<string, string>;
const HEX = /^#(?:[0-9a-f]{3}|[0-9a-f]{6})$/i;

/**
 * UMBFY Palette sidebar (0.105): one palette, opened from the Colours tab. A ready palette shows its colours and
 * contrast and can be used or copied; one of the theme's own can be renamed, have any colour changed, be used,
 * or be deleted. Nothing changes on the theme until the editor chooses an action, and the theme is still saved
 * with its own Save.
 */
@customElement("umbfy-sk-palette-modal")
export class UmbfySkPaletteModalElement extends UmbModalBaseElement<PaletteModalData, PaletteModalValue> {
  @state() private _name = "";
  @state() private _values: Record<string, string> = {};
  #ready = false;

  protected override willUpdate(): void {
    if (this.#ready || !this.data) return;
    this.#ready = true;
    this._name = this.data.palette.name;
    this._values = { ...this.data.palette.values };
  }

  get #editable(): boolean {
    return !!this.data && !this.data.builtIn && !this.data.readonly;
  }

  #finish(action: PaletteModalAction): void {
    this.value = {
      action,
      name: this._name.trim().slice(0, MAX_NAME) || "My palette",
      values: cleanValues(this._values),
    };
    this._submitModal();
  }

  #set(alias: string, raw: string): void {
    const value = raw.trim();
    const next = { ...this._values };
    if (value === "") delete next[alias];
    else next[alias] = value;
    this._values = next;
  }

  override render() {
    const data = this.data;
    if (!data) return nothing;
    const title = data.isNew ? "New palette" : data.builtIn ? `${data.palette.name} (ready palette)` : data.palette.name;
    const valid = typeof this._values.colorPrimary === "string" && HEX.test(this._values.colorPrimary);
    return html`<umb-body-layout headline=${title}>
      <div class="stack">
        ${this.#preview()}
        <uui-box headline="Name">
          ${this.#editable
            ? html`<uui-input
                label="Palette name"
                .value=${this._name}
                maxlength=${MAX_NAME}
                @input=${(e: Event) => (this._name = (e.target as HTMLInputElement).value)}
              ></uui-input>`
            : html`<strong>${data.palette.name}</strong>`}
          ${data.palette.mood ? html`<p class="help">${data.palette.mood}</p>` : nothing}
          ${data.inUse ? html`<p class="in-use"><uui-icon name="icon-check"></uui-icon> This theme uses this palette.</p>` : nothing}
        </uui-box>
        ${GROUPS.map((group) => html`<uui-box headline=${group.title}>
          ${group.fields.map((field) => this.#row(field.alias, field.help, !!field.optional))}
        </uui-box>`)}
        ${this.#checks()}
      </div>
      ${this.#actions(valid)}
    </umb-body-layout>`;
  }

  #row(alias: string, help: string, optional: boolean) {
    const raw = this._values[alias] ?? "";
    const hex = asHex(raw);
    const label = LABEL[alias] ?? alias;
    if (!this.#editable) {
      return html`<div class="row">
        <span class="chip ${hex ? "" : "empty"}" style=${hex ? `--c:${hex}` : ""}></span>
        <span class="name"><strong>${label}</strong><small>${hex ? raw : help}</small></span>
      </div>`;
    }

    return html`<div class="row">
      <input
        type="color"
        class="chip-input"
        aria-label=${`${label} colour`}
        .value=${hex ?? "#ffffff"}
        @input=${(e: Event) => this.#set(alias, (e.target as HTMLInputElement).value)}
      />
      <span class="name"><strong>${label}</strong><small>${help}</small></span>
      <uui-input
        class="hex"
        label=${`${label} value`}
        placeholder=${optional ? "Derived" : "#rrggbb"}
        .value=${raw}
        @change=${(e: Event) => this.#set(alias, (e.target as HTMLInputElement).value)}
      ></uui-input>
      ${optional && raw
        ? html`<uui-button compact look="secondary" label=${`Clear ${label}`} @click=${() => this.#set(alias, "")}>Clear</uui-button>`
        : html`<span class="spacer"></span>`}
    </div>`;
  }

  #preview() {
    const v = this._values;
    const page = asHex(v.colorBackground) ?? "#ffffff";
    const text = asHex(v.colorText) ?? "#1f2937";
    const heading = asHex(v.colorHeading) ?? text;
    const primary = asHex(v.colorPrimary) ?? "#2563eb";
    const dark = asHex(v.colorDark) ?? "#0f172a";
    const strip = ["colorPrimary", "colorSecondary", "colorAccent", "colorBackground", "colorDark"]
      .map((alias) => asHex(v[alias]))
      .filter((c): c is string => !!c);
    return html`<div class="preview" style=${`--page:${page};--text:${text};--heading:${heading};--primary:${primary};--dark:${dark}`}>
      <div class="strip">${strip.map((c) => html`<span style=${`background:${c}`}></span>`)}</div>
      <div class="page">
        <span class="eyebrow">Preview</span>
        <span class="h">A heading in this palette</span>
        <span class="p">Body text reads like this, with <u>a link</u> in the primary colour.</span>
        <span class="btn">Button</span>
      </div>
      <div class="dark"><span class="h">A dark section</span></div>
    </div>`;
  }

  #checks() {
    const checks = paletteChecks(cleanValues(this._values));
    if (checks.length === 0) return nothing;
    return html`<uui-box headline="Readable text (WCAG AA 4.5:1)">
      <ul class="checks">
        ${checks.map((c) => html`<li class=${c.pass ? "pass" : "fail"}>
          <uui-icon name=${c.pass ? "icon-check" : "icon-alert"}></uui-icon>
          ${c.label}: <strong>${c.ratio}:1</strong>${c.pass ? "" : " (below 4.5:1)"}
        </li>`)}
      </ul>
    </uui-box>`;
  }

  #actions(valid: boolean) {
    const data = this.data!;
    const close = html`<uui-button slot="actions" look="secondary" label="Close" @click=${() => this._rejectModal()}></uui-button>`;
    if (data.readonly) return close;
    if (data.builtIn) {
      return html`${close}
        <uui-button slot="actions" look="secondary" label="Copy to my palettes" @click=${() => this.#finish("copy")}></uui-button>
        <uui-button slot="actions" look="primary" color="positive" label="Use this palette" @click=${() => this.#finish("use")}></uui-button>`;
    }

    return html`${data.isNew
        ? nothing
        : html`<uui-button slot="actions" look="secondary" color="danger" label="Delete palette" @click=${() => this.#finish("delete")}></uui-button>`}
      ${close}
      <uui-button slot="actions" look="secondary" label="Save" ?disabled=${!valid} @click=${() => this.#finish("save")}></uui-button>
      <uui-button slot="actions" look="primary" color="positive" label="Save and use" ?disabled=${!valid} @click=${() => this.#finish("save-use")}></uui-button>`;
  }

  static override styles = [
    css`
      .stack { display: grid; gap: var(--uui-size-space-5); }
      .help { margin: 6px 0 0; color: var(--uui-color-text-alt); font-size: 12px; }
      .in-use { display: flex; gap: 6px; align-items: center; margin: 8px 0 0; color: var(--uui-color-positive-standalone); font-size: 12px; }
      uui-input { width: 100%; }
      .row { display: grid; grid-template-columns: 36px 1fr 120px 64px; gap: 10px; align-items: center; padding: 6px 0; }
      .row + .row { border-top: 1px solid var(--uui-color-divider); }
      .name { display: grid; }
      .name small { color: var(--uui-color-text-alt); font-size: 11px; }
      .chip, .chip-input {
        width: 32px; height: 32px; border-radius: 6px; border: 1px solid var(--uui-color-border); background: var(--c, transparent);
        padding: 0; cursor: pointer;
      }
      .chip { cursor: default; }
      .chip.empty { background: repeating-linear-gradient(45deg, #eee 0 4px, #fff 4px 8px); }
      .chip-input::-webkit-color-swatch-wrapper { padding: 0; }
      .chip-input::-webkit-color-swatch { border: none; border-radius: 5px; }
      .preview { border: 1px solid var(--uui-color-border); border-radius: 8px; overflow: hidden; }
      .strip { display: flex; height: 14px; }
      .strip span { flex: 1; }
      .page { display: grid; gap: 6px; padding: 18px; background: var(--page); color: var(--text); justify-items: start; }
      .eyebrow { font-size: 11px; text-transform: uppercase; letter-spacing: .08em; color: var(--primary); }
      .h { font-size: 18px; font-weight: 700; color: var(--heading); }
      .p { font-size: 13px; }
      .p u { color: var(--primary); }
      .btn { margin-top: 4px; padding: 6px 14px; border-radius: 6px; background: var(--primary); color: #fff; font-size: 13px; font-weight: 600; }
      .dark { padding: 12px 18px; background: var(--dark); }
      .dark .h { color: #fff; font-size: 14px; }
      .checks { margin: 0; padding: 0; list-style: none; display: grid; gap: 6px; font-size: 13px; }
      .checks li { display: flex; gap: 6px; align-items: center; }
      .checks .pass uui-icon { color: var(--uui-color-positive-standalone); }
      .checks .fail { color: var(--uui-color-warning-standalone, #a15c00); }
    `,
  ];
}

export default UmbfySkPaletteModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-palette-modal": UmbfySkPaletteModalElement;
  }
}
