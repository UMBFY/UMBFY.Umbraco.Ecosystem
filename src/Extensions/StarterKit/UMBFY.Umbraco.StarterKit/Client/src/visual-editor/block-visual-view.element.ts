import { css, html, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_BLOCK_ENTRY_CONTEXT } from "@umbraco-cms/backoffice/block";
import type { UmbBlockDataType } from "@umbraco-cms/backoffice/block";
import type { UmbBlockEditorCustomViewElement } from "@umbraco-cms/backoffice/block-custom-view";
import { fetchThemeDesignerOptions } from "../api/theme-designer.api.js";
import { visualEditorLabel } from "../shared/preview.js";
import { UMBFY_VISUAL_EDITOR_MODAL } from "./visual-editor.modal.token.js";

type BlockEntryApi = {
  setContentPropertyValue: (alias: string, value: unknown) => void;
  setSettingsPropertyValue: (alias: string, value: unknown) => void;
  getContentElementTypeAlias?: () => string | undefined;
  getContentKey?: () => string | undefined;
  contentElementTypeAlias?: unknown;
};

/**
 * Block Grid custom view: compact block summary + Visual Edit CTA.
 * Native Content/Settings edit actions remain available as the fallback.
 */
@customElement("umbfy-sk-block-visual-view")
export class UmbfySkBlockVisualViewElement extends UmbLitElement implements UmbBlockEditorCustomViewElement {
  @property({ attribute: false })
  content?: UmbBlockDataType;

  @property({ attribute: false })
  settings?: UmbBlockDataType;

  @property({ type: String })
  label?: string;

  @property({ type: String, attribute: "content-key" })
  contentKey?: string;

  @property({ type: String })
  icon?: string;

  @state() private _alias = "";
  @state() private _opening = false;
  @state() private _error?: string;

  #blockEntry?: BlockEntryApi;

  constructor() {
    super();
    this.consumeContext(UMB_BLOCK_ENTRY_CONTEXT, (ctx) => {
      this.#blockEntry = ctx as unknown as BlockEntryApi | undefined;
      if (!ctx) return;
      const entry = ctx as unknown as BlockEntryApi;
      const alias = entry.getContentElementTypeAlias?.();
      if (alias) this._alias = alias;
      this.observe(ctx.contentElementTypeAlias, (a) => {
        if (a) this._alias = a;
      });
    });
  }

  get #displayName(): string {
    return visualEditorLabel(this._alias, this.label);
  }

  get #headingText(): string {
    const heading = this.content?.heading;
    if (heading && typeof heading === "object" && !Array.isArray(heading)) {
      const text = (heading as { text?: unknown }).text;
      if (typeof text === "string" && text.trim()) return text.trim();
    }
    if (typeof this.content?.headline === "string" && this.content.headline.trim()) return this.content.headline.trim();
    return "";
  }

  async #openVisualEdit(event: Event): Promise<void> {
    event.preventDefault();
    event.stopPropagation();
    if (this._opening) return;
    this._opening = true;
    this._error = undefined;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Missing auth");
      const options = await fetchThemeDesignerOptions(async () => auth.getOpenApiConfiguration(), undefined);
      const pages = options.sites.flatMap((s) => s.pages.map((p) => ({ name: `${s.name}: ${p.name}`, url: p.url })));
      const result = await umbOpenModal(this, UMBFY_VISUAL_EDITOR_MODAL, {
        data: {
          contentTypeAlias: this._alias || "umbfyHero",
          label: this.#displayName,
          blockKey: this.contentKey || this.#blockEntry?.getContentKey?.(),
          content: structuredClone(this.content ?? {}),
          settings: structuredClone(this.settings ?? {}),
          pages,
          pageUrl: pages[0]?.url,
        },
      });
      this.#applyResult(result.content, result.settings);
    } catch (error) {
      // Modal reject (cancel / Escape) is expected — only surface real failures.
      if (error != null) {
        this._error = "Visual Edit could not open. Use the native Edit action instead.";
      }
    } finally {
      this._opening = false;
    }
  }

  #applyResult(content: UmbBlockDataType, settings?: UmbBlockDataType): void {
    const entry = this.#blockEntry;
    if (!entry) return;
    for (const [alias, value] of Object.entries(content ?? {})) {
      entry.setContentPropertyValue(alias, value);
    }
    if (settings) {
      for (const [alias, value] of Object.entries(settings)) {
        entry.setSettingsPropertyValue(alias, value);
      }
    }
  }

  override render() {
    const heading = this.#headingText;
    return html`
      <div class="card">
        <div class="card-top">
          <span class="icon" aria-hidden="true"></span>
          <div class="text">
            <strong class="name">${this.#displayName}</strong>
            ${heading ? html`<span class="heading">${heading}</span>` : html`<span class="heading muted">Untitled</span>`}
          </div>
        </div>
        <div class="actions">
          <uui-button
            look="primary"
            color="default"
            label="Visual Edit"
            ?disabled=${this._opening}
            @click=${(e: Event) => void this.#openVisualEdit(e)}
          ></uui-button>
        </div>
        ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : null}
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      box-sizing: border-box;
    }

    .card {
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      gap: 0.75rem;
      height: 100%;
      min-height: 88px;
      box-sizing: border-box;
      padding: 0.85rem 1rem;
      border-radius: 6px;
      background:
        linear-gradient(145deg, rgba(27, 38, 79, 0.06), transparent 55%),
        var(--uui-color-surface, #fff);
      border: 1px solid var(--uui-color-border, #d8d8d8);
      color: var(--uui-color-text, #1a1a1a);
    }

    .card-top {
      display: flex;
      gap: 0.65rem;
      align-items: flex-start;
      min-width: 0;
    }

    .icon {
      flex: 0 0 auto;
      width: 1.5rem;
      height: 1.5rem;
      margin-top: 0.1rem;
      border-radius: 4px;
      background: var(--uui-color-selected, #1b264f);
      opacity: 0.85;
    }

    .text {
      display: grid;
      gap: 0.15rem;
      min-width: 0;
    }

    .name {
      font-size: 0.95rem;
    }

    .heading {
      font-size: 0.85rem;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    .heading.muted {
      opacity: 0.55;
      font-style: italic;
    }

    .actions {
      display: flex;
      justify-content: flex-end;
    }

    .error {
      margin: 0;
      font-size: 0.8rem;
      color: var(--uui-color-danger, #d42054);
    }
  `;
}

export default UmbfySkBlockVisualViewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-block-visual-view": UmbfySkBlockVisualViewElement;
  }
}
