import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { CONTENT_STUDIO_REQUEST_MODAL } from "../../modals/content-request.modal.token.js";
import { documentTabFromHash, openCulture, type DocumentTab } from "./content-requests.shared.js";
import "../content-studio-ai-studio.element.js";
import "../content-studio-workspace.element.js";
import "./content-studio-request-list.element.js";

const TABS: { name: DocumentTab; term: string }[] = [
  { name: "requests", term: "contentStudio_documentTabRequests" },
  { name: "write", term: "contentStudio_documentTabWrite" },
  { name: "check", term: "contentStudio_documentTabCheck" },
];

/** Everything Content Studio offers for the page that is being edited, in one tab of the page editor. */
@customElement("umbfy-content-studio-document")
export class ContentStudioDocumentElement extends UmbLitElement {
  @state()
  private _contentKey = "";

  /** The language that is open in the editor; changes without this element being made again. */
  @state()
  private _culture = openCulture(location.pathname);

  @state()
  private _tab: DocumentTab = documentTabFromHash(location.hash);

  constructor() {
    super();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (workspace) => {
      if (!workspace) return;
      this.observe(workspace.unique, (unique) => (this._contentKey = unique ? String(unique) : ""));
    });
  }

  override connectedCallback() {
    super.connectedCallback();
    window.addEventListener("hashchange", this.#onHash);
    window.addEventListener("changestate", this.#onPath);
    this.#onPath();
  }

  override disconnectedCallback() {
    window.removeEventListener("hashchange", this.#onHash);
    window.removeEventListener("changestate", this.#onPath);
    super.disconnectedCallback();
  }

  #onHash = () => (this._tab = documentTabFromHash(location.hash));

  #onPath = () => (this._culture = openCulture(location.pathname));

  async #ask() {
    const modals = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modals
      ?.open(this, CONTENT_STUDIO_REQUEST_MODAL, {
        data: { contentKey: this._contentKey, culture: this._culture },
      })
      .onSubmit()
      .catch(() => undefined);
  }

  #renderRequests() {
    return html`<uui-box headline=${this.localize.term("contentStudio_requestsForPage")}>
      <div class="ask">
        <p>${this.localize.term("contentStudio_requestsForPageIntro")}</p>
        <uui-button
          look="primary"
          data-testid="cs-request-open"
          ?disabled=${!this._contentKey}
          label=${this.localize.term("contentStudio_requestAsk")}
          @click=${() => void this.#ask()}
        ></uui-button>
      </div>
      ${this._contentKey
        ? html`<umbfy-content-studio-request-list .contentKey=${this._contentKey}></umbfy-content-studio-request-list>`
        : nothing}
    </uui-box>`;
  }

  override render() {
    return html`<uui-tab-group>
        ${TABS.map(
          (tab) => html`<uui-tab
            data-testid=${`cs-document-tab-${tab.name}`}
            label=${this.localize.term(tab.term)}
            ?active=${this._tab === tab.name}
            @click=${() => (this._tab = tab.name)}
          ></uui-tab>`,
        )}
      </uui-tab-group>
      ${this._tab === "write"
        ? html`<umbfy-content-studio-ai-studio .culture=${this._culture}></umbfy-content-studio-ai-studio>`
        : this._tab === "check"
          ? html`<umbfy-content-studio-workspace .culture=${this._culture}></umbfy-content-studio-workspace>`
          : html`<div class="page">${this.#renderRequests()}</div>`}`;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }
      uui-tab-group {
        background: var(--uui-color-surface);
        border-bottom: 1px solid var(--uui-color-border);
        padding: 0 var(--uui-size-layout-1);
      }
      .page {
        padding: var(--uui-size-layout-1);
      }
      .ask {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-4);
        margin-bottom: var(--uui-size-space-4);
      }
      .ask p {
        flex: 1 1 20rem;
        margin: 0;
      }
    `,
  ];
}

export default ContentStudioDocumentElement;
export { ContentStudioDocumentElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-document": ContentStudioDocumentElement;
  }
}
