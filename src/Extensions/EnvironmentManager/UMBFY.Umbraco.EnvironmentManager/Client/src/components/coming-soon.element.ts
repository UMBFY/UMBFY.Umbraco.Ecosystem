import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

@customElement("umbfy-environment-manager-coming-soon")
export class UmbfyEnvironmentManagerComingSoonElement extends UmbLitElement {
  override render() {
    return html`
      <section class="shell">
        <h1>${this.localize.term("environmentManager_comingSoonTitle")}</h1>
        <p>${this.localize.term("environmentManager_comingSoonBody")}</p>
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .shell {
      max-width: 40rem;
      display: grid;
      gap: var(--uui-size-space-3);
    }
    h1 {
      margin: 0;
      font-size: var(--uui-type-h3-size);
    }
    p {
      margin: 0;
      color: var(--uui-color-text-alt);
      line-height: 1.5;
    }
  `;
}

export default UmbfyEnvironmentManagerComingSoonElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-coming-soon": UmbfyEnvironmentManagerComingSoonElement;
  }
}
