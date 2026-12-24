import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "../content-studio-dashboard.element.js";
import "../content-studio-ai-providers.element.js";

export type InterimDestinationMode = "ai-workspace" | "proposals" | "activity";

/**
 * Temporary hosts for destinations scheduled for full rebuild in M3.10.5.
 * Keeps existing functionality reachable without inventing non-functional controls.
 */
@customElement("umbfy-content-studio-interim-destination")
export class ContentStudioInterimDestinationElement extends UmbLitElement {
  @property({ type: String })
  mode: InterimDestinationMode = "proposals";

  #titleKey(): string {
    switch (this.mode) {
      case "ai-workspace":
        return "contentStudio_interimAiTitle";
      case "activity":
        return "contentStudio_interimActivityTitle";
      case "proposals":
      default:
        return "contentStudio_interimProposalsTitle";
    }
  }

  #bodyKey(): string {
    switch (this.mode) {
      case "ai-workspace":
        return "contentStudio_interimAiBody";
      case "activity":
        return "contentStudio_interimActivityBody";
      case "proposals":
      default:
        return "contentStudio_interimProposalsBody";
    }
  }

  override render() {
    return html`
      <div class="page" data-testid=${`cs-interim-${this.mode}`}>
        <header class="header">
          <h1>${this.localize.term(this.#titleKey())}</h1>
          <p class="notice" role="note">${this.localize.term(this.#bodyKey())}</p>
        </header>
        ${this.mode === "ai-workspace"
          ? html`<umbfy-content-studio-ai-providers></umbfy-content-studio-ai-providers>`
          : html`<umbfy-content-studio-dashboard
              .forcedTab=${this.mode === "activity" ? "history" : "proposals"}
              .studioCompact=${true}
            ></umbfy-content-studio-dashboard>`}
      </div>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }

      .page {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
      }

      .header {
        padding: var(--uui-size-space-6) var(--uui-size-space-6) 0;
      }

      .header h1 {
        margin: 0;
        font-size: var(--uui-type-h3-size);
      }

      .notice {
        margin: var(--uui-size-space-2) 0 0;
        color: var(--uui-color-text-alt);
        max-width: 52rem;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-interim-destination": ContentStudioInterimDestinationElement;
  }
}

export default ContentStudioInterimDestinationElement;
export { ContentStudioInterimDestinationElement as element };
