import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { KnowledgeInventoryPage, KnowledgeItemView } from "../../api/content-studio-knowledge-extraction.api.js";
import type { ContentStudioEntityLabel } from "../../api/content-studio-entity-labels.js";
import { labelDocument } from "./knowledge-display.helpers.js";
import { knowledgeSharedStyles } from "./knowledge-shared.styles.js";

@customElement("umbfy-content-studio-bi-knowledge-inventory")
export class ContentStudioBiKnowledgeInventoryElement extends UmbLitElement {
  @property({ attribute: false }) inventory?: KnowledgeInventoryPage;
  @property() inventoryQuery = "";
  @property({ type: Boolean }) inventoryLoading = false;
  @property() inventorySourceId = "";
  @property({ attribute: false }) documentLabels: Record<string, ContentStudioEntityLabel> = {};

  #fire(type: string, detail?: unknown): void {
    this.dispatchEvent(new CustomEvent(type, { detail, bubbles: true, composed: true }));
  }

  #label(id: string): string {
    return labelDocument(this.documentLabels, id);
  }

  override render() {
    return html`
      <uui-box headline=${this.localize.term("contentStudio_biKnowledgeInventory")}>
        <div class="row">
          <uui-form-layout-item class="grow">
            <uui-label slot="label" for="bi-knowledge-search"
              >${this.localize.term("contentStudio_biKnowledgeSearch")}</uui-label
            >
            <uui-input
              id="bi-knowledge-search"
              label=${this.localize.term("contentStudio_biKnowledgeSearch")}
              .value=${this.inventoryQuery}
              @input=${(e: Event) =>
                this.#fire("umbfy-bi-knowledge-inventory-query-change", {
                  query: (e.target as HTMLInputElement).value,
                })}
              @keydown=${(e: KeyboardEvent) => {
                if (e.key === "Enter") this.#fire("umbfy-bi-knowledge-inventory-reload");
              }}
            ></uui-input>
          </uui-form-layout-item>
          <uui-button
            look="secondary"
            .disabled=${this.inventoryLoading}
            @click=${() => this.#fire("umbfy-bi-knowledge-inventory-reload")}
            >${this.localize.term("contentStudio_biKnowledgeSearch")}</uui-button
          >
          ${this.inventorySourceId
            ? html`<uui-button look="secondary" @click=${() => this.#fire("umbfy-bi-knowledge-inventory-clear-filter")}
                >${this.localize.term("contentStudio_biKnowledgeClearFilter")}</uui-button
              >`
            : nothing}
        </div>

        ${this.inventoryLoading
          ? html`<div class="status" role="status"><uui-loader-circle aria-hidden="true"></uui-loader-circle></div>`
          : !this.inventory?.items.length
            ? html`<p class="empty" role="status">${this.localize.term("contentStudio_biKnowledgeInventoryEmpty")}</p>`
            : html`
                <p class="meta">
                  ${this.localize.term("contentStudio_biKnowledgeInventoryCount", String(this.inventory.total))}
                </p>
                <table class="table">
                  <thead>
                    <tr>
                      <th>${this.localize.term("contentStudio_biKnowledgeProperty")}</th>
                      <th>${this.localize.term("contentStudio_biKnowledgeCategory")}</th>
                      <th>${this.localize.term("contentStudio_biKnowledgeExtractedText")}</th>
                      <th>${this.localize.term("contentStudio_biStatus")}</th>
                    </tr>
                  </thead>
                  <tbody>
                    ${this.inventory.items.map((item) => this.#renderInventoryRow(item))}
                  </tbody>
                </table>
              `}
      </uui-box>
    `;
  }

  #renderInventoryRow(item: KnowledgeItemView) {
    const inaccessible = item.contentAccessible === false;
    const text = inaccessible
      ? this.localize.term("contentStudio_biContentInaccessible")
      : item.extractedText.length > 160
        ? `${item.extractedText.slice(0, 160)}…`
        : item.extractedText;
    return html`<tr>
      <td>
        <strong>${item.propertyAlias}</strong>
        ${item.contentKey && !inaccessible
          ? html`<div class="meta">${this.#label(item.contentKey)}</div>`
          : nothing}
      </td>
      <td>${item.knowledgeCategory || item.semanticRole || "—"}</td>
      <td>${text}</td>
      <td>${item.extractionStatus}</td>
    </tr>`;
  }

  static override styles = [knowledgeSharedStyles];
}

export default ContentStudioBiKnowledgeInventoryElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-knowledge-inventory": ContentStudioBiKnowledgeInventoryElement;
  }
}