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
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDraftBlockRender } from "../api/draft-render.api.js";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  PREVIEW_DEVICES,
  PREVIEW_DEVICE_WIDTH,
  PREVIEW_MESSAGE,
  debounce,
  loadEditorPanelRatio,
  postToPreview,
  previewScale,
  saveEditorPanelRatio,
  visualEditorLabel,
  type PreviewDevice,
} from "../shared/preview.js";
import {
  HERO_VARIANT_CHOICES,
  VisualDraftStore,
  type HeroVariantId,
} from "../shared/visual-draft.js";
import {
  normalizeHeadingValue,
  type HeadingValue,
} from "../property-editors/heading-editor.element.js";
import type { VisualEditorModalData, VisualEditorModalValue } from "./visual-editor.modal.token.js";
import "../property-editors/heading-editor.element.js";

type EditorTab = "content" | "layout" | "design" | "advanced";

/**
 * Full-screen Visual Block Editor with a true unsaved Visual Draft Canvas.
 * Typing and settings update the canvas immediately (client patch + debounced server render).
 * Apply writes to the Umbraco Block Grid draft; Cancel discards overlay-only changes.
 */
@customElement("umbfy-sk-visual-editor-modal")
export class UmbfySkVisualEditorModalElement extends UmbModalBaseElement<
  VisualEditorModalData,
  VisualEditorModalValue
> {
  @state() private _tab: EditorTab = "content";
  @state() private _device: PreviewDevice = "desktop";
  @state() private _scale = 1;
  @state() private _editorRatio = loadEditorPanelRatio();
  @state() private _mobilePane: "preview" | "edit" = "edit";
  @state() private _previewStatus: "idle" | "loading" | "ready" | "error" = "idle";
  @state() private _previewError?: string;
  @state() private _documentHtml = "";
  @state() private _dirty = false;
  @state() private _heading: HeadingValue = normalizeHeadingValue(null);
  @state() private _descriptionMarkup = "";
  @state() private _supportingText = "";
  @state() private _variant: HeroVariantId = "centered";
  @state() private _revision = 0;

  @query("#ve-stage") private _stage?: HTMLElement;
  @query("#ve-frame") private _frame?: HTMLIFrameElement;

  #store?: VisualDraftStore;
  #getConfig?: StarterKitAuthConfigProvider;
  #resizeObs?: ResizeObserver;
  #abort?: AbortController;
  #unsub?: () => void;
  #frameReady = false;
  #pendingRevision = 0;

  #scheduleServerRender = debounce(() => void this.#renderDraft(), 220);
  #schedulePatch = debounce(() => this.#postImmediatePatch(), 40);

  override connectedCallback(): void {
    super.connectedCallback();
    const data = this.data;
    if (!data) return;
    this.#store = new VisualDraftStore({
      content: structuredClone(data.content ?? {}),
      settings: structuredClone(data.settings ?? {}),
    });
    this.#syncFromStore();
    this.#unsub = this.#store.subscribe(() => {
      this.#syncFromStore();
      this.#schedulePatch();
      this.#scheduleServerRender();
    });
    this.addEventListener("keydown", this.#onKeyDown);
    void this.#initAuthAndRender();
  }

  override firstUpdated(): void {
    this.#fit();
    if (this._stage && typeof ResizeObserver !== "undefined") {
      this.#resizeObs = new ResizeObserver(() => this.#fit());
      this.#resizeObs.observe(this._stage);
    }
  }

  override disconnectedCallback(): void {
    this.removeEventListener("keydown", this.#onKeyDown);
    this.#resizeObs?.disconnect();
    this.#scheduleServerRender.cancel();
    this.#schedulePatch.cancel();
    this.#abort?.abort();
    this.#unsub?.();
    super.disconnectedCallback();
  }

  #onKeyDown = (event: KeyboardEvent): void => {
    if (event.key !== "Escape") return;
    event.preventDefault();
    event.stopPropagation();
    void this.#close();
  };

  async #initAuthAndRender(): Promise<void> {
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Missing auth");
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      await this.#renderDraft();
    } catch (error) {
      this._previewStatus = "error";
      this._previewError = serverErrorMessage(error) ?? "Could not start the visual canvas.";
    }
  }

  #syncFromStore(): void {
    const store = this.#store;
    if (!store) return;
    this._dirty = store.dirty;
    this._revision = store.revision;
    this._heading = store.getHeading();
    this._descriptionMarkup = store.getDescriptionMarkup();
    this._supportingText =
      typeof store.current.content.supportingText === "string" ? store.current.content.supportingText : "";
    this._variant = store.getVariant();
  }

  #fit(): void {
    this._scale = previewScale(this._stage?.clientWidth ?? 0, this._device);
  }

  #setDevice(device: PreviewDevice): void {
    this._device = device;
    this.#fit();
  }

  async #renderDraft(): Promise<void> {
    if (!this.#getConfig || !this.#store || !this.data) return;
    const revision = this.#store.revision;
    this.#pendingRevision = revision;
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._previewStatus = this._documentHtml ? "ready" : "loading";
    try {
      const result = await requestDraftBlockRender(
        this.#getConfig,
        {
          contentTypeAlias: this.data.contentTypeAlias,
          content: this.#store.current.content,
          settings: this.#store.current.settings,
          blockKey: this.data.blockKey,
          revision,
        },
        this.#abort.signal,
      );
      if (revision !== this.#pendingRevision || revision !== this.#store.revision) {
        return; // stale
      }
      if (result.error && !result.documentHtml) {
        this._previewStatus = "error";
        this._previewError = result.error;
        return;
      }
      this._previewError = undefined;
      this._documentHtml = result.documentHtml;
      this._previewStatus = "ready";
      this.#frameReady = false;
      // Force iframe refresh via srcdoc binding in render().
      await this.updateComplete;
      // srcdoc load is async; patch/select after load handler.
    } catch (error) {
      if ((error as Error)?.name === "AbortError") return;
      this._previewStatus = "error";
      this._previewError = serverErrorMessage(error) ?? "Draft preview failed.";
    }
  }

  #onFrameLoad(): void {
    this.#frameReady = true;
    this.#postImmediatePatch();
    this.#postSelect();
  }

  #postImmediatePatch(): void {
    if (!this.#frameReady || !this.#store) return;
    postToPreview(this._frame, {
      type: PREVIEW_MESSAGE.visualPatch,
      headingText: this.#store.getHeading().text,
      eyebrowText: this.#store.getHeading().eyebrow ?? "",
      descriptionHtml: this.#store.getDescriptionMarkup(),
    });
  }

  #postSelect(): void {
    if (!this.#frameReady || !this.data) return;
    postToPreview(this._frame, {
      type: PREVIEW_MESSAGE.visualSelect,
      blockKey: this.data.blockKey ?? null,
      component: "hero",
      label: visualEditorLabel(this.data.contentTypeAlias, this.data.label),
    });
  }

  #onHeadingChange(e: Event): void {
    const el = e.target as HTMLElement & { value?: HeadingValue };
    if (!el.value || !this.#store) return;
    this.#store.setHeading(el.value);
  }

  #onDescriptionInput(e: Event): void {
    const markup = (e.target as HTMLTextAreaElement).value;
    this.#store?.setDescriptionMarkup(markup);
  }

  #onSupportingInput(e: Event): void {
    this.#store?.setContentProperty("supportingText", (e.target as HTMLTextAreaElement).value);
  }

  #onVariant(id: HeroVariantId): void {
    this.#store?.setVariant(id);
  }

  #onDividerPointerDown(event: PointerEvent): void {
    const host = this.renderRoot.querySelector(".ve") as HTMLElement | null;
    if (!host) return;
    event.preventDefault();
    const startX = event.clientX;
    const startRatio = this._editorRatio;
    const width = host.clientWidth || 1;
    const move = (e: PointerEvent) => {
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
    if (!this.#store) return;
    const snap = this.#store.commitSnapshot();
    this.value = { content: snap.content, settings: snap.settings };
    this._submitModal();
  }

  async #confirmDiscard(): Promise<boolean> {
    if (!this._dirty) return true;
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, {
        data: {
          headline: "Discard visual edits?",
          content:
            "Changes in this overlay have not been applied to the page draft. Discard them?",
          confirmLabel: "Discard",
          color: "danger",
        },
      });
      this.#store?.rollback();
      return true;
    } catch {
      return false;
    }
  }

  async #cancel(): Promise<void> {
    if (await this.#confirmDiscard()) this._rejectModal();
  }

  async #close(): Promise<void> {
    if (await this.#confirmDiscard()) this._rejectModal();
  }

  get #title(): string {
    return `Edit ${visualEditorLabel(this.data?.contentTypeAlias, this.data?.label)}`;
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
            <span class="ve-badge" title="Canvas shows unsaved overlay state">Unsaved draft</span>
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
            <div class="ve-mobile-tabs" role="group" aria-label="Panel">
              <button type="button" class="ve-chip" aria-pressed=${this._mobilePane === "preview"} @click=${() => (this._mobilePane = "preview")}>Preview</button>
              <button type="button" class="ve-chip" aria-pressed=${this._mobilePane === "edit"} @click=${() => (this._mobilePane = "edit")}>Edit</button>
            </div>
            <uui-button label="Close" look="secondary" compact @click=${() => void this.#close()}></uui-button>
          </div>
        </header>

        <div class="ve-body">
          <section class="ve-preview" aria-label="Visual draft canvas">
            <div class="ve-stage" id="ve-stage">
              ${this._documentHtml
                ? html`<iframe
                    id="ve-frame"
                    title="Unsaved visual draft"
                    .srcdoc=${this._documentHtml}
                    style="width:${PREVIEW_DEVICE_WIDTH[this._device]}px;height:${Math.round(100 / this._scale)}%;transform:scale(${this._scale})"
                    @load=${() => this.#onFrameLoad()}
                  ></iframe>`
                : html`<div class="ve-empty" role="status">
                    ${this._previewStatus === "error"
                      ? html`<strong>Preview unavailable</strong><p>${this._previewError}</p>
                          <uui-button label="Retry" look="secondary" @click=${() => void this.#renderDraft()}></uui-button>`
                      : html`<strong>Loading visual canvas…</strong><p>Rendering your unsaved block with the Starter Kit renderer.</p>`}
                  </div>`}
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
              ${this.#tabButton("layout", "Layout")}
              ${this.#tabButton("design", "Design")}
              ${this.#tabButton("advanced", "Advanced")}
            </div>
            <div class="ve-panel" role="tabpanel">
              ${this._tab === "content" ? this.#contentTab() : nothing}
              ${this._tab === "layout" ? this.#layoutTab() : nothing}
              ${this._tab === "design" ? this.#designTab() : nothing}
              ${this._tab === "advanced" ? this.#advancedTab() : nothing}
            </div>
          </aside>
        </div>

        <footer class="ve-footer">
          <div class="ve-status">
            <span class=${this._dirty ? "ve-unsaved" : "ve-saved"}>
              ${this._dirty ? "Unsaved overlay changes (live on canvas)" : "No overlay changes"}
            </span>
            <span class="ve-preview-status">${this.#statusLabel()}</span>
          </div>
          <div class="ve-actions">
            <uui-button label="Refresh canvas" look="secondary" @click=${() => void this.#renderDraft()}></uui-button>
            <uui-button label="Cancel" look="secondary" @click=${() => void this.#cancel()}></uui-button>
            <uui-button
              label="Apply Changes"
              look="primary"
              color="positive"
              ?disabled=${!this._dirty}
              @click=${() => this.#apply()}
            ></uui-button>
          </div>
        </footer>
      </div>
    `;
  }

  #statusLabel(): string {
    switch (this._previewStatus) {
      case "loading":
        return "Rendering…";
      case "ready":
        return `Canvas ready · rev ${this._revision}`;
      case "error":
        return "Canvas error";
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
    return html`
      <div class="ve-fields">
        <umbfy-sk-heading-editor
          .value=${this._heading}
          @change=${(e: Event) => this.#onHeadingChange(e)}
        ></umbfy-sk-heading-editor>
        <label class="ve-field">
          <span>Description (rich text)</span>
          <textarea
            rows="5"
            .value=${this._descriptionMarkup}
            @input=${(e: Event) => this.#onDescriptionInput(e)}
            aria-describedby="ve-rte-hint"
          ></textarea>
          <span id="ve-rte-hint" class="ve-hint">Markup is preserved as the existing rich-text value. Changes appear on the canvas while you type — before Apply.</span>
        </label>
        <label class="ve-field">
          <span>Supporting text</span>
          <textarea
            rows="2"
            .value=${this._supportingText}
            @input=${(e: Event) => this.#onSupportingInput(e)}
          ></textarea>
        </label>
      </div>
    `;
  }

  #layoutTab(): TemplateResult {
    return html`
      <div class="ve-fields">
        <div class="ve-field">
          <span>Layout variant</span>
          <div class="ve-variants" role="group" aria-label="Hero layout">
            ${HERO_VARIANT_CHOICES.map(
              (v) => html`<button
                type="button"
                class="ve-variant"
                aria-pressed=${this._variant === v.id}
                @click=${() => this.#onVariant(v.id)}
              >
                <span class="ve-variant-thumb" data-variant=${v.id} aria-hidden="true"></span>
                <strong>${v.label}</strong>
                <span class="ve-hint">${v.description}</span>
              </button>`,
            )}
          </div>
        </div>
      </div>
    `;
  }

  #designTab(): TemplateResult {
    return html`
      <div class="ve-fields">
        <p class="ve-hint">Background, spacing and appearance stay on the native Settings editor for full property-editor fidelity. Layout variants above update the canvas immediately.</p>
        <p class="ve-hint">Theme tokens come from the active site theme. Use the Theme Designer for unsaved theme previews.</p>
      </div>
    `;
  }

  #advancedTab(): TemplateResult {
    return html`
      <div class="ve-fields">
        <dl class="ve-meta">
          <div><dt>Element</dt><dd><code>${this.data?.contentTypeAlias ?? "—"}</code></dd></div>
          <div><dt>Block key</dt><dd><code>${this.data?.blockKey ?? "—"}</code></dd></div>
          <div><dt>Variant</dt><dd><code>${this._variant}</code></dd></div>
          <div><dt>Draft revision</dt><dd><code>${this._revision}</code></dd></div>
        </dl>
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

    .ve-header-main { display: flex; align-items: center; gap: 0.6rem; }
    .ve-title { font-size: 1.05rem; }
    .ve-badge {
      font-size: 0.75rem; font-weight: 600; letter-spacing: 0.02em; text-transform: uppercase;
      padding: 0.15rem 0.45rem; border-radius: 3px;
      background: var(--uui-color-warning, #f5c26b); color: #3a2a00;
    }
    .ve-header-tools { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
    .ve-devices, .ve-mobile-tabs { display: inline-flex; gap: 0.25rem; }

    .ve-chip, .ve-tab {
      appearance: none; border: 1px solid var(--uui-color-border, #ccc);
      background: var(--uui-color-surface, #fff); color: inherit; border-radius: 4px;
      padding: 0.3rem 0.55rem; font: inherit; font-size: 0.85rem; cursor: pointer;
    }
    .ve-chip[aria-pressed="true"], .ve-tab[aria-selected="true"] {
      background: var(--uui-color-selected, #1b264f);
      border-color: var(--uui-color-selected, #1b264f);
      color: var(--uui-color-selected-contrast, #fff);
    }

    .ve-body {
      display: grid;
      grid-template-columns: minmax(0, var(--ve-preview, 70%)) 6px minmax(240px, var(--ve-editor, 30%));
      min-height: 0;
      background: radial-gradient(circle at 10% 0%, rgba(27, 38, 79, 0.06), transparent 45%),
        linear-gradient(180deg, #eef1f6 0%, #e4e8ef 100%);
    }

    .ve-preview, .ve-editor { min-width: 0; min-height: 0; display: flex; flex-direction: column; }
    .ve-stage {
      flex: 1; overflow: auto; display: flex; justify-content: center; align-items: flex-start; padding: 12px;
    }
    .ve-stage iframe {
      border: 0; transform-origin: top center; background: #fff;
      box-shadow: 0 8px 28px rgba(0, 0, 0, 0.18);
    }
    .ve-empty { margin: 2rem auto; max-width: 28rem; text-align: center; display: grid; gap: 0.5rem; justify-items: center; }

    .ve-divider {
      cursor: col-resize;
      background: linear-gradient(90deg, transparent, rgba(0, 0, 0, 0.08), transparent);
      border-left: 1px solid var(--uui-color-border, #d0d0d0);
      border-right: 1px solid var(--uui-color-border, #d0d0d0);
    }
    .ve-divider:hover { background: var(--uui-color-focus, #3879ff); opacity: 0.35; }

    .ve-editor {
      background: var(--uui-color-surface, #fff);
      border-left: 1px solid var(--uui-color-border, #d8d8d8);
    }
    .ve-tabs {
      display: flex; gap: 0.25rem; padding: 0.6rem 0.75rem 0;
      border-bottom: 1px solid var(--uui-color-border, #e5e5e5);
    }
    .ve-tab { border-bottom-left-radius: 0; border-bottom-right-radius: 0; border-bottom: 0; }
    .ve-panel { flex: 1; overflow: auto; padding: 0.75rem; }
    .ve-fields { display: grid; gap: 0.85rem; }
    .ve-field { display: grid; gap: 0.3rem; font-size: 0.9rem; }
    .ve-field > span:first-child { font-weight: 600; }
    .ve-field textarea {
      width: 100%; box-sizing: border-box; font: inherit; padding: 0.45rem 0.55rem;
      border: 1px solid var(--uui-color-border, #ccc); border-radius: 4px;
      background: var(--uui-color-surface, #fff); resize: vertical;
    }
    .ve-hint { margin: 0; font-size: 0.82rem; line-height: 1.4; opacity: 0.8; }

    .ve-variants { display: grid; gap: 0.5rem; }
    .ve-variant {
      display: grid; gap: 0.2rem; text-align: left; padding: 0.55rem 0.65rem;
      border: 1px solid var(--uui-color-border, #ccc); border-radius: 8px;
      background: var(--uui-color-surface, #fff); color: inherit; cursor: pointer; font: inherit;
    }
    .ve-variant[aria-pressed="true"] {
      border-color: var(--uui-color-selected, #1b264f);
      box-shadow: inset 0 0 0 1px var(--uui-color-selected, #1b264f);
    }
    .ve-variant-thumb {
      display: block; height: 36px; border-radius: 4px; margin-bottom: 0.25rem;
      background: linear-gradient(90deg, #d8dde8 40%, #eef1f6 40%);
    }
    .ve-variant-thumb[data-variant="centered"] { background: linear-gradient(#c5cde0, #eef1f6); }
    .ve-variant-thumb[data-variant="split-left"] { background: linear-gradient(90deg, #1b264f 48%, #d8dde8 48%); }
    .ve-variant-thumb[data-variant="split-right"] { background: linear-gradient(90deg, #d8dde8 52%, #1b264f 52%); }
    .ve-variant-thumb[data-variant="background"] { background: linear-gradient(120deg, #1b264f, #3879ff); }
    .ve-variant-thumb[data-variant="minimal"] { background: #f3f4f7; border: 1px dashed #bbb; }

    .ve-meta { margin: 0; display: grid; gap: 0.65rem; }
    .ve-meta div { display: grid; gap: 0.15rem; }
    .ve-meta dt { font-size: 0.75rem; text-transform: uppercase; letter-spacing: 0.04em; opacity: 0.7; }
    .ve-meta dd { margin: 0; word-break: break-all; }

    .ve-footer {
      display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem;
      padding: 0.65rem 1rem; border-top: 1px solid var(--uui-color-border, #d8d8d8);
      background: var(--uui-color-surface-alt, #f6f6f6);
    }
    .ve-status { display: flex; flex-wrap: wrap; gap: 0.75rem; font-size: 0.85rem; }
    .ve-unsaved { color: var(--uui-color-warning-standalone, #ad7a00); font-weight: 600; }
    .ve-actions { display: flex; flex-wrap: wrap; gap: 0.4rem; }
    .ve-mobile-tabs { display: none; }

    @media (max-width: 900px) {
      :host { width: 100vw; height: 100vh; max-width: 100vw; max-height: 100vh; }
      .ve-body { grid-template-columns: 1fr; }
      .ve-divider { display: none; }
      .ve[data-pane="preview"] .ve-editor,
      .ve[data-pane="edit"] .ve-preview { display: none; }
      .ve-mobile-tabs { display: inline-flex; }
      .ve-devices { display: none; }
    }
  `;
}

export default UmbfySkVisualEditorModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-visual-editor-modal": UmbfySkVisualEditorModalElement;
  }
}
