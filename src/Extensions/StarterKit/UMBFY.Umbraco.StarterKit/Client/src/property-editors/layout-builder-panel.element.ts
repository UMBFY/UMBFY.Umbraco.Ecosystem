import { css, html, customElement, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { startFooterFromStyle } from "../api/footer-builder.api.js";
import { startHeaderFromStyle } from "../api/header-builder.api.js";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";

type BuilderStep = "idle" | "confirm" | "working" | "done" | "exists" | "error";

/** Result of "Start from this style" (FooterBuilderStartResult / HeaderBuilderStartResult on the server). */
interface StartResult {
  created: boolean;
  message: string;
  rows: string[];
}

const START: Record<LayoutKind, (config: StarterKitAuthConfigProvider, key: string, replace: boolean) => Promise<StartResult>> = {
  header: startHeaderFromStyle,
  footer: startFooterFromStyle,
};

export type LayoutKind = "header" | "footer";

/**
 * "Build it yourself" (SK-08.6 footer, SK-08.7 header): turns the current Header or Footer Style and its content
 * into a Custom Layout (rows of blocks), saved as a draft. Shown under the Header and Footer Designers.
 */
@customElement("umbfy-sk-layout-builder-panel")
export class UmbfySkLayoutBuilderPanelElement extends UmbLitElement {
  @property() kind: LayoutKind = "footer";

  @state() private _step: BuilderStep = "idle";
  @state() private _result?: StartResult;
  @state() private _error?: string;
  @state() private _documentKey?: string;
  #getConfig?: StarterKitAuthConfigProvider;

  constructor() {
    super();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (workspace) => {
      this._documentKey = workspace?.getUnique() ?? undefined;
    });
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (auth) this.#getConfig = async () => auth.getOpenApiConfiguration();
    });
  }

  override render() {
    if (!this._documentKey) return nothing;
    const name = this.kind;
    const Name = name === "header" ? "Header" : "Footer";
    return html`<section class="fb" aria-labelledby="fb-title">
      <p class="cd-label" id="fb-title">Build it yourself</p>
      <p class="cd-help">
        Want to move and restyle every part? Turn this ${name} into a <strong>Custom ${Name} Layout</strong>: rows of blocks
        with their own background and spacing${name === "header" ? html`, floating bars and a top bar` : nothing}. Your current
        style and content are copied into it as a starting point.
      </p>
      ${this.#body(name)}
    </section>`;
  }

  #body(name: string) {
    switch (this._step) {
      case "confirm":
        return html`<p class="cd-help fb-warn">This saves the ${name} (not published). Save your other changes on this page first: they are reloaded from the last save.</p>
          <div class="fb-actions">
            <uui-button look="primary" label="Create the custom ${name}" @click=${() => this.#start(false)}></uui-button>
            <uui-button look="secondary" label="Cancel" @click=${() => (this._step = "idle")}></uui-button>
          </div>`;
      case "working":
        return html`<uui-loader-bar></uui-loader-bar>`;
      case "done":
        return html`<div class="fb-ok" role="status">
            <p><strong>${this._result?.message}</strong></p>
            ${this._result?.rows.length ? html`<ul>${this._result.rows.map((r) => html`<li>${r}</li>`)}</ul>` : nothing}
          </div>
          <uui-button look="primary" label="Reload to see it" @click=${() => location.reload()}></uui-button>`;
      case "exists":
        return html`<p class="cd-help fb-warn" role="status">${this._result?.message}</p>
          <div class="fb-actions">
            <uui-button look="primary" color="danger" label="Replace the custom ${name}" @click=${() => this.#start(true)}></uui-button>
            <uui-button look="secondary" label="Keep it" @click=${() => (this._step = "idle")}></uui-button>
          </div>`;
      case "error":
        return html`<p class="cd-help fb-warn" role="alert">${this._error}</p>
          <uui-button look="secondary" label="Try again" @click=${() => (this._step = "confirm")}></uui-button>`;
      default:
        return html`<uui-button look="outline" label="Build a custom ${name} from this style" @click=${() => (this._step = "confirm")}></uui-button>`;
    }
  }

  async #start(replace: boolean): Promise<void> {
    if (!this.#getConfig || !this._documentKey) return;
    this._step = "working";
    try {
      this._result = await START[this.kind](this.#getConfig, this._documentKey, replace);
      this._step = this._result.created ? "done" : "exists";
    } catch (error) {
      this._error = serverErrorMessage(error) ?? `The custom ${this.kind} could not be created. Save the page and try again.`;
      this._step = "error";
    }
  }

  static override styles = css`
    :host { display: block; }
    .fb { margin-top: 12px; padding: 12px 14px; border: 1px dashed var(--uui-color-border-emphasis); border-radius: 10px; display: grid; gap: 8px; justify-items: start; }
    .fb p { margin: 0; }
    .cd-label { font-weight: 600; }
    .cd-help { display: block; color: var(--uui-color-text-alt); font-size: 12px; }
    .fb-actions { display: flex; gap: 8px; flex-wrap: wrap; }
    .fb-warn { color: var(--uui-color-text); }
    .fb-ok ul { margin: 4px 0 0; padding-left: 18px; font-size: 13px; }
  `;
}

export default UmbfySkLayoutBuilderPanelElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-layout-builder-panel": UmbfySkLayoutBuilderPanelElement;
  }
}
