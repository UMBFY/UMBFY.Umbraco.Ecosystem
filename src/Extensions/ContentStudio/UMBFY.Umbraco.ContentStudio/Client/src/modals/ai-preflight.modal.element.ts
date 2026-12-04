import { css, customElement, html, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type { AiPreflightModalData, AiPreflightModalValue } from "./ai-preflight.modal.token.js";

@customElement("umbfy-content-studio-ai-preflight-modal")
export class ContentStudioAiPreflightModalElement extends UmbModalBaseElement<
  AiPreflightModalData,
  AiPreflightModalValue
> {
  #confirm() {
    this.value = { confirmed: true };
    this.modalContext?.submit();
  }

  #cancel() {
    this.value = { confirmed: false };
    this.modalContext?.reject();
  }

  override render() {
    const data = this.data;
    if (!data) return nothing;

    return html`
      <umb-body-layout headline=${this.localize.term("contentStudio_aiPreflightTitle")}>
        <div class="body">
          <p>${this.localize.term("contentStudio_aiPreflightIntro")}</p>
          <dl class="facts">
            <dt>${this.localize.term("contentStudio_aiPreflightDocument")}</dt>
            <dd>${data.documentName}</dd>
            <dt>${this.localize.term("contentStudio_aiPreflightCulture")}</dt>
            <dd>${data.culture || this.localize.term("contentStudio_aiPreflightInvariant")}</dd>
            <dt>${this.localize.term("contentStudio_aiPreflightProperties")}</dt>
            <dd>${data.propertyLabels.join(", ") || "—"}</dd>
            <dt>${this.localize.term("contentStudio_aiPreflightHost")}</dt>
            <dd>${data.connectionHost}</dd>
            <dt>${this.localize.term("contentStudio_aiPreflightConnection")}</dt>
            <dd>${data.connectionName} · ${data.modelId}</dd>
            <dt>${this.localize.term("contentStudio_aiPreflightCategories")}</dt>
            <dd>${data.dataCategories.join(", ")}</dd>
            <dt>${this.localize.term("contentStudio_aiPreflightEstimate")}</dt>
            <dd>
              ${this.localize.term("contentStudio_aiPreflightEstimateValue", String(data.estimatedUsage))}
            </dd>
          </dl>
          <p class="notice" role="note">${this.localize.term("contentStudio_aiPreflightNoSave")}</p>
        </div>
        <div slot="actions">
          <uui-button look="secondary" @click=${() => this.#cancel()}
            >${this.localize.term("contentStudio_aiConnectionCancel")}</uui-button
          >
          <uui-button look="primary" color="positive" @click=${() => this.#confirm()}
            >${this.localize.term("contentStudio_aiPreflightConfirm")}</uui-button
          >
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = [
    css`
      .body {
        padding: var(--uui-size-layout-1);
      }
      .facts {
        display: grid;
        grid-template-columns: max-content 1fr;
        gap: var(--uui-size-space-2) var(--uui-size-space-4);
      }
      .facts dt {
        font-weight: 600;
      }
      .notice {
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

export default ContentStudioAiPreflightModalElement;
export { ContentStudioAiPreflightModalElement as element };
