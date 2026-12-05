import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ManifestSectionView } from "@umbraco-cms/backoffice/section";
import "../content-studio-dashboard.element.js";
import "../content-studio-ai-providers.element.js";
import "../content-studio-mappings-settings.element.js";
import "../content-studio-business-intelligence.element.js";

type HostMode =
  | "ai-workspace"
  | "content-explorer"
  | "health"
  | "business-brand"
  | "knowledge"
  | "proposals"
  | "activity"
  | "settings";

/**
 * Thin Studio section hosts that reuse existing screens without redesigning them in M3.10.1.
 * Later milestones can replace these hosts with purpose-built destinations.
 */
@customElement("umbfy-content-studio-view-host")
export class ContentStudioViewHostElement extends UmbLitElement {
  @property({ attribute: false })
  manifest?: ManifestSectionView;

  @property({ type: String })
  mode: HostMode = "content-explorer";

  #resolvedMode(): HostMode {
    const pathname = this.manifest?.meta?.pathname;
    switch (pathname) {
      case "ai-workspace":
        return "ai-workspace";
      case "health":
        return "health";
      case "business-brand":
        return "business-brand";
      case "knowledge":
        return "knowledge";
      case "proposals":
        return "proposals";
      case "activity":
        return "activity";
      case "settings":
        return "settings";
      case "content-explorer":
      default:
        return this.mode || "content-explorer";
    }
  }

  override render() {
    switch (this.#resolvedMode()) {
      case "ai-workspace":
        return html`
          <div class="host" data-testid="cs-view-ai-workspace">
            <umbfy-content-studio-ai-providers></umbfy-content-studio-ai-providers>
          </div>
        `;
      case "business-brand":
        return html`
          <div class="host" data-testid="cs-view-business">
            <umbfy-content-studio-business-intelligence></umbfy-content-studio-business-intelligence>
          </div>
        `;
      case "knowledge":
        return html`
          <div class="host" data-testid="cs-view-knowledge">
            <umbfy-content-studio-business-intelligence></umbfy-content-studio-business-intelligence>
          </div>
        `;
      case "settings":
        return html`
          <div class="host settings" data-testid="cs-view-settings">
            <umbfy-content-studio-ai-providers></umbfy-content-studio-ai-providers>
            <umbfy-content-studio-mappings-settings></umbfy-content-studio-mappings-settings>
          </div>
        `;
      case "health":
      case "proposals":
      case "activity":
      case "content-explorer":
      default:
        return html`
          <div class="host" data-testid="cs-view-${this.mode}">
            <umbfy-content-studio-dashboard></umbfy-content-studio-dashboard>
          </div>
        `;
    }
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }

      .host {
        min-height: 100%;
      }

      .settings {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-5);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-view-host": ContentStudioViewHostElement;
  }
}

export default ContentStudioViewHostElement;
export { ContentStudioViewHostElement as element };
