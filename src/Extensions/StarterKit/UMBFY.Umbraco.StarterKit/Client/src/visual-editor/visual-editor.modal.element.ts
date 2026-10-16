import {
  css,
  html,
  nothing,
  customElement,
  state,
  query,
  type TemplateResult,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_CONFIRM_MODAL, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import type { UmbBlockDataType } from "@umbraco-cms/backoffice/block";
import {
  PREVIEW_DEVICES,
  PREVIEW_DEVICE_WIDTH,
  PREVIEW_MESSAGE,
  componentSlug,
  debounce,
  loadEditorPanelRatio,
  postToPreview,
  previewScale,
  saveEditorPanelRatio,
  visualEditPreviewUrl,
  visualEditorLabel,
  type PreviewDevice,
} from "../shared/preview.js";
import {
  normalizeHeadingValue,
  type HeadingValue,
} from "../property-editors/heading-editor.element.js";
import type { VisualEditorModalData, VisualEditorModalValue } from "./visual-editor.modal.token.js";
import "../property-editors/heading-editor.element.js";

type EditorTab = "content" | "design" | "advanced";

/**
 * Full-screen Visual Block Editor: live site preview (left) + compact property panel (right).
 * Apply writes values back to the Block Grid draft; nothing is published from this overlay.
 */
@customElement("umbfy-sk-visual-editor-modal")
export class UmbfySkVisualEditorModalElement extends UmbModalBaseElement<
  VisualEditorModalData,
  VisualEditorModalValue
> {
  @state() private _tab: EditorTab = "content";
  @state() private _device: PreviewDevice = "desktop";
  @state() private _scale = 1;
  @state() private _pageUrl = "";
  @state() private _frameSrc = "";
  @state() private _previewStatus: "idle" | "loading" | "ready" | "error" = "idle";
  @state() private _dirty = false;
  @state() private _editorRatio = loadEditorPanelRatio();
  @state() private _mobilePane: "preview" | "edit" = "edit";
  @state() private _content: UmbBlockDataType = {};
  @state() private _settings: UmbBlockDataType = {};
  @state() private _baseline = "";

  @query("#ve-stage") private _stage?: HTMLElement;
  @query("#ve-frame") private _frame?: HTMLIFrameElement;

  #frameReady = false;
  #resizeObs?: ResizeObserver;
  #selectPreview = debounce(() => this.#postSelect(), 80);

  override connectedCallback(): void {
    super.connectedCallback();
    const data = this.data;
    if (!data) return;
    this._content = structuredClone(data.content ?? {});
    this._settings = structuredClone(data.settings ?? {});
    this._baseline = this.#fingerprint(this._content, this._settings);
    const pages = data.pages ?? [];
    this._pageUrl = data.pageUrl || pages[0]?.url || "";
    if (this._pageUrl) {
      this._previewStatus = "loading";
      this._frameSrc = visualEditPreviewUrl(this._pageUrl);
    } else {
      this._previewStatus = "error";
    }
  }

  override firstUpdated(): void {
    this.#fit();
    if (this._stage && typeof ResizeObserver !== "undefined") {
      this.#resizeObs = new ResizeObserver(() => this.#fit());
      this.#resizeObs.observe(this._stage);
    }
  }

  override disconnectedCallback(): void {
    this.#resizeObs?.disconnect();
    this.#selectPreview.cancel();
    super.disconnectedCallback();
  }

  #fingerprint(content: UmbBlockDataType, settings: UmbBlockDataType): string {
    try {
      return JSON.stringify({ content, settings });
    } catch {
      return "";
    }
  }

  #markDirty(): void {
    this._dirty = this.#fingerprint(this._content, this._settings) !== this._baseline;
  }

  #fit(): void {
    this._scale = previewScale(this._stage?.clientWidth ?? 0, this._device);
  }

  #setDevice(device: PreviewDevice): void {
    this._device = device;
    this.#fit();
  }

  #setPage(url: string): void {
    this._pageUrl = url;
    this.#frameReady = false;
    this._previewStatus = "loading";
    this._frameSrc = visualEditPreviewUrl(url);
  }

  #onFrameLoad(): void {
    this.#frameReady = true;
    this._previewStatus = "ready";
    this.#postSelect();
  }

  #refreshPreview(): void {
    if (!this._pageUrl) return;
    this.#frameReady = false;
    this._previewStatus = "loading";
    // Bust cache so unsupported edits still get a fresh published render.
    this._frameSrc = visualEditPreviewUrl(this._pageUrl) + `&_=${Date.now()}`;
  }

  #postSelect(): void {
    if (!this.#frameReady || !this.data) return;
    postToPreview(this._frame, {
      type: PREVIEW_MESSAGE.visualSelect,
      blockKey: this.data.blockKey ?? null,
      component: componentSlug(this.data.contentTypeAlias),
      label: visualEditorLabel(this.data.contentTypeAlias, this.data.label),
    });
  }

  #setHeading(value: HeadingValue): void {
    this._content = { ...this._content, heading: value };
    this.#markDirty();
    this.#selectPreview();
  }

  #setText(alias: string, value: string): void {
    this._content = { ...this._content, [alias]: value };
    this.#markDirty();
    this.#selectPreview();
  }

  #onDividerPointerDown(event: PointerEvent): void {
    const host = this.renderRoot.querySelector(".ve") as HTMLElement | null;
    if (!host) return;
    event.preventDefault();
    const startX = event.clientX;
    const startRatio = this._editorRatio;
    const width = host.clientWidth || 1;
    const move = (e: PointerEvent) => {
      // Dragging left expands the editor (right panel).
      const delta = (startX - e.clientX) / width;
      this._editorRatio = saveEditorPanelRatio(startRatio + delta);
    };
    const up = () => {
      window.removeEventListener("pointermove", move);
      window.removeEventListener("pointerup", up);
    };
    window.addEventListener("pointermove", move);
    window.addEventListener("pointerup", up);
  }

  #apply(): void {
    this.value = { content: this._content, settings: this._settings };
    this._submitModal();
  }

  #cancel(): void {
    this._rejectModal();
  }

  async #close(): Promise<void> {
    if (!this._dirty) {
      this._rejectModal();
      return;
    }
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, {
        data: {
          headline: "Discard visual edits?",
          content: "Changes in this overlay have not been applied to the page draft. Discard them?",
          confirmLabel: "Discard",
          color: "danger",
        },
      });
      this._rejectModal();
    } catch {
      /* kept open */
    }
  }

  get #title(): string {
    return `Edit ${visualEditorLabel(this.data?.contentTypeAlias, this.data?.label)}`;
  }

  get #pages(): Array<{ name: string; url: string }> {
    return this.data?.pages?.length
      ? this.data.pages
      : this._pageUrl
        ? [{ name: "Current page", url: this._pageUrl }]
        : [];
  }

  override render() {
    const editorPct = Math.round(this._editorRatio * 100);
    const previewPct = 100 - editorPct;
    return html`
      <div
        class="ve"
        style="--ve-editor:${editorPct}%;--ve-preview:${previewPct}%"
        data-pane=${this._mobilePane}
      >
        <header class="ve-header">
          <div class="ve-header-main">
            <strong class="ve-title">${this.#title}</strong>
            <span class="ve-badge" title="Changes stay in the Umbraco draft until you save or publish">Draft only</span>
          </div>
          <div class="ve-header-tools">
            <div class="ve-devices" role="group" aria-label="Preview size">
              ${PREVIEW_DEVICES.map(
                (d) => html`<button
                  type="button"
                  class="ve-chip"
                  aria-pressed=${this._device === d.id}
                  @click=${() => this.#setDevice(d.id)}
                >${d.label}</button>`,
              )}
            </div>
            ${this.#pages.length
              ? html`<label class="ve-page">
                  <span class="uui-sr-only">Preview page</span>
                  <select
                    aria-label="Preview page"
                    .value=${this._pageUrl}
                    @change=${(e: Event) => this.#setPage((e.target as HTMLSelectElement).value)}
                  >
                    ${this.#pages.map((p) => html`<option value=${p.url} ?selected=${p.url === this._pageUrl}>${p.name}</option>`)}
                  </select>
                </label>`
              : nothing}
            <div class="ve-mobile-tabs" role="group" aria-label="Panel">
              <button type="button" class="ve-chip" aria-pressed=${this._mobilePane === "preview"} @click=${() => (this._mobilePane = "preview")}>Preview</button>
              <button type="button" class="ve-chip" aria-pressed=${this._mobilePane === "edit"} @click=${() => (this._mobilePane = "edit")}>Edit</button>
            </div>
            <uui-button label="Close" look="secondary" compact @click=${() => void this.#close()}></uui-button>
          </div>
        </header>

        <div class="ve-body">
          <section class="ve-preview" aria-label="Live website preview">
            <div class="ve-stage" id="ve-stage">
              ${this._frameSrc
                ? html`<iframe
                    id="ve-frame"
                    title="Website preview"
                    src=${this._frameSrc}
                    style="width:${PREVIEW_DEVICE_WIDTH[this._device]}px;height:${Math.round(100 / this._scale)}%;transform:scale(${this._scale})"
                    @load=${() => this.#onFrameLoad()}
                  ></iframe>`
                : html`<p class="ve-empty">No preview page is available. Create a website page first, or open Visual Edit from a page that has a public URL.</p>`}
            </div>
          </section>

          <div
            class="ve-divider"
            role="separator"
            aria-orientation="vertical"
            aria-label="Resize editor panel"
            @pointerdown=${(e: PointerEvent) => this.#onDividerPointerDown(e)}
          ></div>

          <aside class="ve-editor" aria-label="Block editor">
            <div class="ve-tabs" role="tablist" aria-label="Editor sections">
              ${this.#tabButton("content", "Content")}
              ${this.#tabButton("design", "Design")}
              ${this.#tabButton("advanced", "Advanced")}
            </div>
            <div class="ve-panel" role="tabpanel">
              ${this._tab === "content" ? this.#contentTab() : nothing}
              ${this._tab === "design" ? this.#designTab() : nothing}
              ${this._tab === "advanced" ? this.#advancedTab() : nothing}
            </div>
          </aside>
        </div>

        <footer class="ve-footer">
          <div class="ve-status">
            <span class=${this._dirty ? "ve-unsaved" : "ve-saved"}>${this._dirty ? "Unsaved overlay changes" : "No overlay changes"}</span>
            <span class="ve-preview-status">${this.#statusLabel()}</span>
          </div>
          <div class="ve-actions">
            <uui-button label="Refresh preview" look="secondary" @click=${() => this.#refreshPreview()}></uui-button>
            <uui-button label="Cancel" look="secondary" @click=${() => this.#cancel()}></uui-button>
            <uui-button label="Apply Changes" look="primary" color="positive" ?disabled=${!this._dirty} @click=${() => this.#apply()}></uui-button>
          </div>
        </footer>
      </div>
    `;
  }

  #statusLabel(): string {
    switch (this._previewStatus) {
      case "loading":
        return "Preview loading…";
      case "ready":
        return "Preview ready";
      case "error":
        return "Preview unavailable";
      default:
        return "";
    }
  }

  #tabButton(id: EditorTab, label: string): TemplateResult {
    return html`<button
      type="button"
      role="tab"
      class="ve-tab"
      aria-selected=${this._tab === id}
      @click=${() => (this._tab = id)}
    >${label}</button>`;
  }

  #contentTab(): TemplateResult {
    const heading = normalizeHeadingValue(this._content.heading);
    const description = typeof this._content.description === "string" ? this._content.description : "";
    const supporting =
      typeof this._content.supportingText === "string"
        ? this._content.supportingText
        : typeof this._content.intro === "string"
          ? this._content.intro
          : "";
    return html`
      <div class="ve-fields">
        <umbfy-sk-heading-editor
          .value=${heading}
          @change=${(e: Event) => {
            const el = e.target as HTMLElement & { value?: HeadingValue };
            if (el.value) this.#setHeading(el.value);
          }}
        ></umbfy-sk-heading-editor>
        <label class="ve-field">
          <span>Description</span>
          <textarea
            rows="3"
            .value=${description}
            @input=${(e: Event) => this.#setText("description", (e.target as HTMLTextAreaElement).value)}
          ></textarea>
        </label>
        <label class="ve-field">
          <span>Supporting text</span>
          <textarea
            rows="2"
            .value=${supporting}
            @input=${(e: Event) => this.#setText("supportingText", (e.target as HTMLTextAreaElement).value)}
          ></textarea>
        </label>
        <p class="ve-hint">Media, buttons and nested blocks stay in the native Block Grid editor. Apply returns these fields to the draft without publishing.</p>
      </div>
    `;
  }

  #designTab(): TemplateResult {
    const variant =
      typeof this._settings.variant === "string"
        ? this._settings.variant
        : typeof this._content.variant === "string"
          ? this._content.variant
          : "";
    return html`
      <div class="ve-fields">
        <label class="ve-field">
          <span>Variant id</span>
          <input
            type="text"
            .value=${variant}
            @input=${(e: Event) => {
              const v = (e.target as HTMLInputElement).value;
              this._settings = { ...this._settings, variant: v };
              this.#markDirty();
            }}
          />
        </label>
        <p class="ve-hint">Full design controls (appearance, spacing, backgrounds) remain in the native settings editor. Use Refresh after unsupported changes.</p>
      </div>
    `;
  }

  #advancedTab(): TemplateResult {
    return html`
      <div class="ve-fields">
        <dl class="ve-meta">
          <div><dt>Element</dt><dd><code>${this.data?.contentTypeAlias ?? "—"}</code></dd></div>
          <div><dt>Block key</dt><dd><code>${this.data?.blockKey ?? "—"}</code></dd></div>
          <div><dt>Content keys</dt><dd><code>${Object.keys(this._content).join(", ") || "—"}</code></dd></div>
        </dl>
        <p class="ve-hint">Advanced diagnostics for support. Prefer Content and Design for routine edits.</p>
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      width: min(96vw, 1600px);
      max-width: 96vw;
      height: min(92vh, 980px);
      max-height: 92vh;
    }

    .ve {
      display: grid;
      grid-template-rows: auto 1fr auto;
      height: 100%;
      background: var(--uui-color-surface, #fff);
      color: var(--uui-color-text, #1a1a1a);
      border-radius: var(--uui-border-radius, 6px);
      overflow: hidden;
      box-shadow: 0 12px 48px rgba(0, 0, 0, 0.28);
    }

    .ve-header {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem 1rem;
      padding: 0.75rem 1rem;
      border-bottom: 1px solid var(--uui-color-border, #d8d8d8);
      background: var(--uui-color-surface-alt, #f6f6f6);
    }

    .ve-header-main {
      display: flex;
      align-items: center;
      gap: 0.6rem;
    }

    .ve-title {
      font-size: 1.05rem;
    }

    .ve-badge {
      font-size: 0.75rem;
      font-weight: 600;
      letter-spacing: 0.02em;
      text-transform: uppercase;
      padding: 0.15rem 0.45rem;
      border-radius: 3px;
      background: var(--uui-color-warning, #f5c26b);
      color: #3a2a00;
    }

    .ve-header-tools {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.5rem;
    }

    .ve-devices,
    .ve-mobile-tabs {
      display: inline-flex;
      gap: 0.25rem;
    }

    .ve-chip,
    .ve-tab {
      appearance: none;
      border: 1px solid var(--uui-color-border, #ccc);
      background: var(--uui-color-surface, #fff);
      color: inherit;
      border-radius: 4px;
      padding: 0.3rem 0.55rem;
      font: inherit;
      font-size: 0.85rem;
      cursor: pointer;
    }

    .ve-chip[aria-pressed="true"],
    .ve-tab[aria-selected="true"] {
      background: var(--uui-color-selected, #1b264f);
      border-color: var(--uui-color-selected, #1b264f);
      color: var(--uui-color-selected-contrast, #fff);
    }

    .ve-page select {
      max-width: 16rem;
      font: inherit;
      padding: 0.3rem 0.45rem;
      border-radius: 4px;
      border: 1px solid var(--uui-color-border, #ccc);
      background: var(--uui-color-surface, #fff);
    }

    .ve-body {
      display: grid;
      grid-template-columns: minmax(0, var(--ve-preview, 70%)) 6px minmax(240px, var(--ve-editor, 30%));
      min-height: 0;
      background:
        radial-gradient(circle at 10% 0%, rgba(27, 38, 79, 0.06), transparent 45%),
        linear-gradient(180deg, #eef1f6 0%, #e4e8ef 100%);
    }

    .ve-preview {
      min-width: 0;
      min-height: 0;
      display: flex;
      flex-direction: column;
    }

    .ve-stage {
      flex: 1;
      overflow: auto;
      display: flex;
      justify-content: center;
      align-items: flex-start;
      padding: 12px;
    }

    .ve-stage iframe {
      border: 0;
      transform-origin: top center;
      background: #fff;
      box-shadow: 0 8px 28px rgba(0, 0, 0, 0.18);
    }

    .ve-empty {
      margin: 2rem auto;
      max-width: 28rem;
      text-align: center;
      opacity: 0.85;
    }

    .ve-divider {
      cursor: col-resize;
      background: linear-gradient(90deg, transparent, rgba(0, 0, 0, 0.08), transparent);
      border-left: 1px solid var(--uui-color-border, #d0d0d0);
      border-right: 1px solid var(--uui-color-border, #d0d0d0);
    }

    .ve-divider:hover,
    .ve-divider:focus-visible {
      background: var(--uui-color-focus, #3879ff);
      opacity: 0.35;
    }

    .ve-editor {
      min-width: 0;
      min-height: 0;
      display: flex;
      flex-direction: column;
      background: var(--uui-color-surface, #fff);
      border-left: 1px solid var(--uui-color-border, #d8d8d8);
    }

    .ve-tabs {
      display: flex;
      gap: 0.25rem;
      padding: 0.6rem 0.75rem 0;
      border-bottom: 1px solid var(--uui-color-border, #e5e5e5);
    }

    .ve-tab {
      border-bottom-left-radius: 0;
      border-bottom-right-radius: 0;
      border-bottom: 0;
    }

    .ve-panel {
      flex: 1;
      overflow: auto;
      padding: 0.75rem;
    }

    .ve-fields {
      display: grid;
      gap: 0.85rem;
    }

    .ve-field {
      display: grid;
      gap: 0.3rem;
      font-size: 0.9rem;
    }

    .ve-field span {
      font-weight: 600;
    }

    .ve-field textarea,
    .ve-field input {
      width: 100%;
      box-sizing: border-box;
      font: inherit;
      padding: 0.45rem 0.55rem;
      border: 1px solid var(--uui-color-border, #ccc);
      border-radius: 4px;
      background: var(--uui-color-surface, #fff);
      resize: vertical;
    }

    .ve-hint {
      margin: 0;
      font-size: 0.82rem;
      line-height: 1.4;
      opacity: 0.8;
    }

    .ve-meta {
      margin: 0;
      display: grid;
      gap: 0.65rem;
    }

    .ve-meta div {
      display: grid;
      gap: 0.15rem;
    }

    .ve-meta dt {
      font-size: 0.75rem;
      text-transform: uppercase;
      letter-spacing: 0.04em;
      opacity: 0.7;
    }

    .ve-meta dd {
      margin: 0;
      word-break: break-all;
    }

    .ve-footer {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
      padding: 0.65rem 1rem;
      border-top: 1px solid var(--uui-color-border, #d8d8d8);
      background: var(--uui-color-surface-alt, #f6f6f6);
    }

    .ve-status {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      font-size: 0.85rem;
    }

    .ve-unsaved {
      color: var(--uui-color-warning-standalone, #ad7a00);
      font-weight: 600;
    }

    .ve-actions {
      display: flex;
      flex-wrap: wrap;
      gap: 0.4rem;
    }

    .ve-mobile-tabs {
      display: none;
    }

    @media (max-width: 900px) {
      :host {
        width: 100vw;
        height: 100vh;
        max-width: 100vw;
        max-height: 100vh;
      }

      .ve-body {
        grid-template-columns: 1fr;
        grid-template-rows: 1fr;
      }

      .ve-divider {
        display: none;
      }

      .ve[data-pane="preview"] .ve-editor,
      .ve[data-pane="edit"] .ve-preview {
        display: none;
      }

      .ve-mobile-tabs {
        display: inline-flex;
      }

      .ve-devices {
        display: none;
      }
    }
  `;
}

export default UmbfySkVisualEditorModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-visual-editor-modal": UmbfySkVisualEditorModalElement;
  }
}
