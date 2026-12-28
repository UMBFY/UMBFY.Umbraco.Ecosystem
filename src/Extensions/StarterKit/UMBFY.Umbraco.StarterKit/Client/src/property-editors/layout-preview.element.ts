import { css, html, customElement, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { phoneView, toPreview, type LayoutKind, type PreviewItem, type PreviewRow } from "../shared/layout-preview.js";

const LAYOUT_ALIAS: Record<LayoutKind, string> = { header: "headerLayout", footer: "footerLayout" };

/**
 * Layout Preview (SK-08.8): a live sketch of the Custom Header or Footer Layout right above its grid. It shows
 * where each block sits (placeholders, not the real website), which rows float, and on Phone what moves into the
 * phone menu. Read-only: it never writes a value.
 */
@customElement("umbfy-sk-layout-preview")
export class UmbfySkLayoutPreviewElement extends UmbLitElement {
  @property({ attribute: false })
  public value: unknown;

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    const kind = config?.getValueByAlias<string>("kind");
    const next: LayoutKind = kind === "footer" ? "footer" : "header";
    if (next !== this._kind) {
      this._kind = next;
      this.#observe();
    }
  }

  @state() private _kind: LayoutKind = "header";
  @state() private _rows: PreviewRow[] = [];
  @state() private _device: "desktop" | "phone" = "desktop";
  #dataset?: typeof UMB_PROPERTY_DATASET_CONTEXT.TYPE;

  constructor() {
    super();
    this.consumeContext(UMB_PROPERTY_DATASET_CONTEXT, (dataset) => {
      this.#dataset = dataset;
      this.#observe();
    });
  }

  async #observe(): Promise<void> {
    if (!this.#dataset) return;
    this.observe(
      await this.#dataset.propertyValueByAlias<unknown>(LAYOUT_ALIAS[this._kind]),
      (layout) => (this._rows = toPreview(layout, this._kind)),
      "_layout",
    );
  }

  override render() {
    const name = this._kind === "header" ? "header" : "footer";
    if (this._rows.length === 0) {
      return html`<p class="empty">No rows yet: the ${name} uses its ${name === "header" ? "Header" : "Footer"} Style. Add a row below to build it yourself.</p>`;
    }

    const phone = this._device === "phone";
    const view = phone && this._kind === "header" ? phoneView(this._rows) : { rows: this._rows, menu: [] as PreviewItem[] };
    return html`
      <div class="bar">
        <span class="hint">Sketch: placeholders show where each block sits.</span>
        <uui-button-group>
          <uui-button compact look=${phone ? "outline" : "primary"} label="Desktop" @click=${() => (this._device = "desktop")}></uui-button>
          <uui-button compact look=${phone ? "primary" : "outline"} label="Phone" @click=${() => (this._device = "phone")}></uui-button>
        </uui-button-group>
      </div>
      <div class="canvas ${phone ? "canvas--phone" : ""} canvas--${this._kind}" role="img" aria-label=${this.#describe(view.rows)}>
        ${view.rows.map((row) => this.#row(row, phone))}
        ${this._kind === "header" ? html`<div class="page" aria-hidden="true"></div>` : nothing}
      </div>
      ${phone && this._kind === "header" && view.menu.length > 0
        ? html`<div class="drawer"><span class="drawer-title">Phone menu</span>${view.menu.map((i) => this.#item(i))}</div>`
        : nothing}
    `;
  }

  #row(row: PreviewRow, phone: boolean) {
    const zones = this._kind === "header" ? row.zones.filter((z) => z.alias !== "center" || z.items.length > 0) : row.zones;
    const classes = [
      "row",
      `row--${row.height}`,
      row.floating ? "row--floating" : "",
      row.tinted ? "row--tinted" : "",
      row.dark ? "row--dark" : "",
      row.hidden ? "row--hidden" : "",
      this._kind === "footer" && !phone ? `row--cols-${zones.length} row--${row.widths ?? "equal"}` : "",
    ].join(" ");
    return html`<div class=${classes}>
      ${row.name || row.hidden ? html`<span class="row-name">${row.name ?? ""}${row.hidden ? " (hidden)" : ""}</span>` : nothing}
      ${phone && this._kind === "header" ? this.#phoneBar(zones) : html`<div class="zones">
        ${zones.map(
          (zone) => html`<div class="zone zone--${zone.alias}">
            ${zone.items.length === 0 ? html`<span class="zone-empty">${zone.label}</span>` : zone.items.map((item) => this.#item(item))}
          </div>`,
        )}
      </div>`}
    </div>`;
  }

  /** On phones the zones flow as one bar with the menu button at the end, as on the website. */
  #phoneBar(zones: { items: PreviewItem[] }[]) {
    const items = zones.flatMap((z) => z.items);
    const toggle = items.filter((i) => i.type === "menu");
    return html`<div class="phone-bar">${items.filter((i) => i.type !== "menu").map((i) => this.#item(i))}<span class="spacer"></span>${toggle.map((i) => this.#item(i))}</div>`;
  }

  #item(item: PreviewItem) {
    const flags = [item.hidden ? "hidden" : "", ...item.hiddenOn.map((d) => `not on ${d}`)].filter(Boolean).join(", ");
    return html`<span class="chip chip--${item.type} ${item.hidden ? "chip--hidden" : ""}" title=${flags || item.label}>
      <span class="chip-label">${item.label}</span>${item.detail ? html`<span class="chip-detail">${item.detail}</span>` : nothing}
    </span>`;
  }

  #describe(rows: PreviewRow[]): string {
    return rows
      .map((r, i) => `Row ${i + 1}${r.floating ? " (floating)" : ""}: ` + r.zones.map((z) => `${z.label}: ${z.items.map((it) => it.label).join(", ") || "empty"}`).join("; "))
      .join(". ");
  }

  static override styles = css`
    :host { display: block; }
    .empty { margin: 0; color: var(--uui-color-text-alt); font-size: 13px; }
    .bar { display: flex; align-items: center; justify-content: space-between; gap: 8px; margin-bottom: 8px; }
    .hint { font-size: 12px; color: var(--uui-color-text-alt); }
    .canvas {
      --c-surface: #fff; --c-line: #d7dce3; --c-ink: #1f2937; --c-muted: #6b7280; --c-dark: #1e293b; --c-page: #eef2f6;
      display: grid; gap: 6px; padding: 10px; background: var(--c-page); border-radius: 10px; border: 1px solid var(--c-line);
      color: var(--c-ink); font-size: 12px; overflow: hidden;
    }
    .canvas--phone { max-width: 300px; }
    .row { position: relative; background: var(--c-surface); border: 1px dashed var(--c-line); border-radius: 4px; padding: 8px; }
    .row--compact { padding-block: 3px; }
    .row--tall { padding-block: 16px; }
    .row--tinted { background: #e0e7ff; }
    .row--dark { background: var(--c-dark); color: #f8fafc; border-color: transparent; }
    .row--floating { margin-inline: 14px; border-radius: 14px; border-style: solid; box-shadow: 0 4px 12px rgba(15, 23, 42, .12); }
    .row--hidden { opacity: .45; }
    .row:has(.row-name) { padding-top: 16px; }
    .row--compact:has(.row-name) { padding-top: 14px; }
    .phone-bar { display: flex; flex-wrap: wrap; gap: 4px; align-items: center; }
    .phone-bar .spacer { flex: 1 1 auto; }
    .row-name { position: absolute; top: 2px; left: 8px; font-size: 10px; color: var(--c-muted); }
    .row--dark .row-name { color: #cbd5e1; }
    .zones { display: grid; grid-template-columns: minmax(0, 1fr) auto minmax(0, 1fr); gap: 8px; align-items: center; }
    .canvas--header .zones:not(:has(.zone--center)) { grid-template-columns: minmax(0, 1fr) auto; }
    .zone { display: flex; flex-wrap: wrap; gap: 4px; align-items: center; min-height: 22px; min-width: 0; }
    .zone--center { justify-content: center; }
    .zone--end { justify-content: flex-end; }
    .zone-empty { font-size: 10px; color: var(--c-muted); opacity: .7; }
    .canvas--footer .zones { grid-template-columns: repeat(var(--cols, 1), minmax(0, 1fr)); align-items: start; }
    .canvas--footer .zone { flex-direction: column; align-items: flex-start; }
    .row--cols-2 .zones { --cols: 2; } .row--cols-3 .zones { --cols: 3; } .row--cols-4 .zones { --cols: 4; }
    .row--cols-2.row--wide-first .zones { grid-template-columns: 2fr 1fr; }
    .row--cols-2.row--wide-last .zones { grid-template-columns: 1fr 2fr; }
    .row--cols-3.row--wide-first .zones { grid-template-columns: 2fr 1fr 1fr; }
    .row--cols-3.row--wide-middle .zones { grid-template-columns: 1fr 2fr 1fr; }
    .row--cols-3.row--wide-last .zones { grid-template-columns: 1fr 1fr 2fr; }
    .row--cols-4.row--wide-first .zones { grid-template-columns: 2fr 1fr 1fr 1fr; }
    .row--cols-4.row--wide-last .zones { grid-template-columns: 1fr 1fr 1fr 2fr; }
    .canvas--phone .zones { display: flex; flex-wrap: wrap; justify-content: space-between; }
    .canvas--footer.canvas--phone .zones { flex-direction: column; }
    .chip {
      display: inline-flex; flex-direction: column; gap: 1px; padding: 3px 8px; border-radius: 4px; max-width: 100%;
      background: rgba(100, 116, 139, .14); border: 1px solid rgba(100, 116, 139, .3); line-height: 1.2;
    }
    .chip-label { font-weight: 600; white-space: nowrap; }
    .chip-detail { font-size: 10px; opacity: .8; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .chip--logo { background: rgba(37, 99, 235, .14); border-color: rgba(37, 99, 235, .4); }
    .chip--menu { background: rgba(5, 150, 105, .14); border-color: rgba(5, 150, 105, .4); }
    .chip--buttons { background: rgba(217, 119, 6, .18); border-color: rgba(217, 119, 6, .45); }
    .chip--search, .chip--languages { background: rgba(14, 165, 233, .14); border-color: rgba(14, 165, 233, .4); }
    .chip--text, .chip--legal { background: rgba(124, 58, 237, .12); border-color: rgba(124, 58, 237, .35); }
    .chip--custom { border-style: dashed; }
    .chip--hidden { opacity: .45; text-decoration: line-through; }
    .row--dark .chip { background: rgba(255, 255, 255, .14); border-color: rgba(255, 255, 255, .3); }
    .page { height: 34px; border-radius: 4px; background: repeating-linear-gradient(-45deg, transparent 0 8px, rgba(100, 116, 139, .08) 8px 16px); }
    .drawer { margin-top: 8px; max-width: 300px; display: flex; flex-direction: column; align-items: flex-start; gap: 4px; padding: 10px; border: 1px solid var(--uui-color-border); border-radius: 10px; }
    .drawer-title { font-size: 11px; font-weight: 600; color: var(--uui-color-text-alt); }
  `;
}

export default UmbfySkLayoutPreviewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-layout-preview": UmbfySkLayoutPreviewElement;
  }
}
