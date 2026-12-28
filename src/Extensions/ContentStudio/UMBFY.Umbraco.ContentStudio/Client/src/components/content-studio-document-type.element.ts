import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import "./content-studio-mappings-settings.element.js";

/** What Content Studio uses each field of the open document type for, in a tab of the document type editor. */
@customElement("umbfy-content-studio-document-type")
export class ContentStudioDocumentTypeElement extends UmbLitElement {
  @state()
  private _typeKey = "";

  constructor() {
    super();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (workspace) => {
      if (!workspace) return;
      this.observe(workspace.unique, (unique) => (this._typeKey = unique ? String(unique) : ""));
    });
  }

  override render() {
    return this._typeKey
      ? html`<umbfy-content-studio-mappings-settings .typeKey=${this._typeKey}></umbfy-content-studio-mappings-settings>`
      : nothing;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
  `;
}

export default ContentStudioDocumentTypeElement;
export { ContentStudioDocumentTypeElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-document-type": ContentStudioDocumentTypeElement;
  }
}
