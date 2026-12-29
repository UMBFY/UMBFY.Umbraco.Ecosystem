import { html, css, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ManifestSection, UmbSectionElement } from "@umbraco-cms/backoffice/section";
import { INQIVO_OVERVIEW_PATH } from "../constants.js";
import InqivoOverviewElement from "./inqivo-overview.element.js";

@customElement("umbfy-inqivo-section")
export class InqivoSectionElement extends UmbLitElement implements UmbSectionElement {
  manifest?: ManifestSection;
  // Hub sets this when hosting the package; the single Overview does not need a second sidebar.
  umbfyHosted = false;

  private readonly _routes = [
    { path: INQIVO_OVERVIEW_PATH, component: InqivoOverviewElement },
    { path: "", component: InqivoOverviewElement },
    {
      path: "**",
      component: async () => (await import("@umbraco-cms/backoffice/router")).UmbRouteNotFoundElement,
    },
  ];

  override render() {
    return html`<umb-section-main>
      <umb-router-slot .routes=${this._routes}></umb-router-slot>
    </umb-section-main>`;
  }

  static override styles = css`
    :host { display: flex; flex: 1 1 auto; height: 100%; min-width: 0; }
    umb-section-main { display: flex; flex: 1; min-width: 0; overflow: auto; }
    umb-router-slot { display: block; flex: 1; min-width: 0; }
  `;
}

declare global {
  interface HTMLElementTagNameMap { "umbfy-inqivo-section": InqivoSectionElement; }
}

export default InqivoSectionElement;
export { InqivoSectionElement as element };
