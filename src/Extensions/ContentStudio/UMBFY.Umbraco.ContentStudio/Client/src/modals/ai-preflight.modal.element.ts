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
          <p class="intro">${this.localize.term("contentStudio_aiPreflightIntro")}</p>
          <uui-box>
            <dl class="facts">
              <div class="fact">
                <dt>${this.localize.term("contentStudio_aiPreflightDocument")}</dt>
                <dd>${data.documentName}</dd>
              </div>
              <div class="fact">
                <dt>${this.localize.term("contentStudio_aiPreflightCulture")}</dt>
                <dd>${data.culture || this.localize.term("contentStudio_aiPreflightInvariant")}</dd>
              </div>
              <div class="fact">
                <dt>${this.localize.term("contentStudio_aiPreflightProperties")}</dt>
                <dd>${data.propertyLabels.join(", ") || "—"}</dd>
              </div>
              ${data.businessProfileName
                ? html`<div class="fact">
                    <dt>${this.localize.term("contentStudio_aiStudioBusinessProfile")}</dt>
                    <dd>${data.businessProfileName}</dd>
                  </div>`
                : nothing}
              ${data.generationObjective
                ? html`<div class="fact">
                    <dt>${this.localize.term("contentStudio_aiStudioOperation")}</dt>
                    <dd>${data.generationObjective}</dd>
                  </div>`
                : nothing}
              <div class="fact">
                <dt>${this.localize.term("contentStudio_aiPreflightHost")}</dt>
                <dd>${data.connectionHost}</dd>
              </div>
              <div class="fact">
                <dt>${this.localize.term("contentStudio_aiPreflightConnection")}</dt>
                <dd>${data.connectionName} · ${data.modelId}</dd>
              </div>
              ${data.continuesWith.length
                ? html`<div class="fact">
                    <dt>${this.localize.term("contentStudio_aiPreflightContinues")}</dt>
                    <dd>${data.continuesWith.join(", ")}</dd>
                  </div>`
                : nothing}
              <div class="fact">
                <dt>${this.localize.term("contentStudio_aiPreflightCategories")}</dt>
                <dd>${data.dataCategories.join(", ")}</dd>
              </div>
              <div class="fact">
                <dt>${this.localize.term("contentStudio_aiPreflightEstimate")}</dt>
                <dd>
                  ${this.localize.term("contentStudio_aiPreflightEstimateValue", String(data.estimatedUsage))}
                </dd>
              </div>
            </dl>
          </uui-box>
          <uui-box>
            <p class="notice" role="note">${this.localize.term("contentStudio_aiPreflightNoSave")}</p>
          </uui-box>
        </div>
        <div slot="actions">
          <uui-button
            look="secondary"
            label=${this.localize.term("contentStudio_aiConnectionCancel")}
            @click=${() => this.#cancel()}
            >${this.localize.term("contentStudio_aiConnectionCancel")}</uui-button
          >
          <uui-button
            look="primary"
            color="positive"
            label=${this.localize.term("contentStudio_aiPreflightConfirm")}
            @click=${() => this.#confirm()}
            >${this.localize.term("contentStudio_aiPreflightConfirm")}</uui-button
          >
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = [
    css`
      .body {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
        padding: var(--uui-size-layout-1);
      }

      .intro {
        margin: 0;
      }

      .facts {
        margin: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
      }

      .fact {
        display: grid;
        grid-template-columns: minmax(8rem, 12rem) 1fr;
        gap: var(--uui-size-space-3);
        align-items: start;
      }

      .fact dt {
        margin: 0;
        font-weight: 600;
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .fact dd {
        margin: 0;
      }

      .notice {
        margin: 0;
        color: var(--uui-color-text-alt);
      }

      @media (max-width: 520px) {
        .fact {
          grid-template-columns: 1fr;
          gap: var(--uui-size-space-1);
        }
      }
    `,
  ];
}

export default ContentStudioAiPreflightModalElement;
export { ContentStudioAiPreflightModalElement as element };
