import { html, css, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ManifestSection, UmbSectionElement } from "@umbraco-cms/backoffice/section";
import { INQIVO_OVERVIEW_PATH, INQIVO_FORMS_PATH, INQIVO_SUBMISSIONS_PATH } from "../constants.js";
import InqivoFormsElement from "./inqivo-forms.element.js";
import InqivoSubmissionsElement from "./inqivo-submissions.element.js";
import InqivoOverviewElement from "./inqivo-overview.element.js";

@customElement("umbfy-inqivo-section")
export class InqivoSectionElement extends UmbLitElement implements UmbSectionElement {
  manifest?: ManifestSection;
  // Hub supplies the shared sidebar when hosting this section.
  umbfyHosted = false;

  private readonly _routes = [
    { path: INQIVO_OVERVIEW_PATH, component: InqivoOverviewElement },
    { path: INQIVO_FORMS_PATH, component: InqivoFormsElement },
    { path: INQIVO_SUBMISSIONS_PATH, component: InqivoSubmissionsElement },
    { path: "", component: InqivoOverviewElement },
    {
      path: "**",
      component: async () => (await import("@umbraco-cms/backoffice/router")).UmbRouteNotFoundElement,
    },
  ];

  override render() {
    return html`<div class="section-content">
      <umb-router-slot .routes=${this._routes}></umb-router-slot>
    </div>`;
  }

  static override styles = css`
    :host { display: flex; flex: 1 1 auto; width: 100%; height: 100%; min-width: 0; }
    /* The Hub/native backoffice already provides the section shell. A nested
       umb-section-main shrinks its shadow main to intrinsic content width. */
    .section-content { display: block; flex: 1 1 0; width: 100%; min-width: 0; min-height: 0; overflow: auto; }
    umb-router-slot { display: block; width: 100%; min-width: 0; }
  `;
}

declare global {
  interface HTMLElementTagNameMap { "umbfy-inqivo-section": InqivoSectionElement; }
}

export default InqivoSectionElement;
export { InqivoSectionElement as element };
