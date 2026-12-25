import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ManifestSectionView } from "@umbraco-cms/backoffice/section";
import "./content-studio-content-explorer.element.js";
import "./content-studio-component-explorer.element.js";
import "./content-studio-health-workspace.element.js";
import "./content-studio-knowledge-workspace.element.js";
import "./content-studio-settings-workspace.element.js";
import "./content-studio-ai-connectors.element.js";
import "./content-studio-ai-workspace.element.js";
import "./content-studio-page-composer.element.js";
import "./content-studio-activity-workspace.element.js";
import "./content-studio-proposals-workspace.element.js";
import "../content-studio-business-intelligence.element.js";

type HostMode =
  | "create-page"
  | "ai-workspace"
  | "content-explorer"
  | "component-explorer"
  | "health"
  | "business-brand"
  | "knowledge"
  | "proposals"
  | "activity"
  | "ai-connectors"
  | "settings";

/**
 * Studio section destinations. Purpose-built screens including M3.10.5 AI Workspace / Proposals / Activity.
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
      case "create-page":
        return "create-page";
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
      case "ai-connectors":
        return "ai-connectors";
      case "settings":
        return "settings";
      case "component-explorer":
        return "component-explorer";
      case "content-explorer":
      default:
        return this.mode || "content-explorer";
    }
  }

  override render() {
    switch (this.#resolvedMode()) {
      case "content-explorer":
        return html`
          <div class="host" data-testid="cs-view-content-explorer">
            <umbfy-content-studio-content-explorer></umbfy-content-studio-content-explorer>
          </div>
        `;
      case "component-explorer":
        return html`
          <div class="host" data-testid="cs-view-component-explorer">
            <umbfy-content-studio-component-explorer></umbfy-content-studio-component-explorer>
          </div>
        `;
      case "health":
        return html`
          <div class="host" data-testid="cs-view-health">
            <umbfy-content-studio-health-workspace></umbfy-content-studio-health-workspace>
          </div>
        `;
      case "business-brand":
        return html`
          <div class="host" data-testid="cs-view-business">
            <umbfy-content-studio-business-intelligence
              .studioSurface=${"business"}
            ></umbfy-content-studio-business-intelligence>
          </div>
        `;
      case "knowledge":
        return html`
          <div class="host" data-testid="cs-view-knowledge">
            <umbfy-content-studio-knowledge-workspace></umbfy-content-studio-knowledge-workspace>
          </div>
        `;
      case "ai-connectors":
        return html`
          <div class="host" data-testid="cs-view-ai-connectors">
            <umbfy-content-studio-ai-connectors></umbfy-content-studio-ai-connectors>
          </div>
        `;
      case "settings":
        return html`
          <div class="host" data-testid="cs-view-settings">
            <umbfy-content-studio-settings-workspace></umbfy-content-studio-settings-workspace>
          </div>
        `;
      case "create-page":
        return html`
          <div class="host" data-testid="cs-view-create-page">
            <umbfy-content-studio-page-composer></umbfy-content-studio-page-composer>
          </div>
        `;
      case "ai-workspace":
        return html`
          <div class="host" data-testid="cs-view-ai-workspace">
            <umbfy-content-studio-ai-workspace></umbfy-content-studio-ai-workspace>
          </div>
        `;
      case "proposals":
        return html`
          <div class="host" data-testid="cs-view-proposals">
            <umbfy-content-studio-proposals-workspace></umbfy-content-studio-proposals-workspace>
          </div>
        `;
      case "activity":
        return html`
          <div class="host" data-testid="cs-view-activity">
            <umbfy-content-studio-activity-workspace></umbfy-content-studio-activity-workspace>
          </div>
        `;
      default:
        return html`
          <div class="host" data-testid="cs-view-content-explorer">
            <umbfy-content-studio-content-explorer></umbfy-content-studio-content-explorer>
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
