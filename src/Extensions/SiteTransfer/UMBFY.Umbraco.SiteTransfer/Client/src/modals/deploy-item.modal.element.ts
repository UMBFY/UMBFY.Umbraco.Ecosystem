import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type { DeployItem } from "../ui/deploy-item.js";
import "../components/deploy.element.js";

/** "Push to" and "Pull from" on an item in a tree. */
@customElement("umbfy-em-deploy-item-modal")
export class UmbfyEmDeployItemModalElement extends UmbModalBaseElement<{ item: DeployItem }, never> {
  override render() {
    const item = this.data?.item;
    if (!item) return html``;
    return html`
      <umb-body-layout
        headline=${this.localize.term(
          item.direction === "pull" ? "siteTransfer_pullHeadline" : "siteTransfer_pushHeadline",
          item.name,
        )}
      >
        <umbfy-site-transfer-deploy .item=${item}></umbfy-site-transfer-deploy>
        <uui-button
          slot="actions"
          label=${this.localize.term("general_close")}
          @click=${() => this.modalContext?.reject()}
        ></uui-button>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    umbfy-site-transfer-deploy {
      display: grid;
    }
  `;
}

export default UmbfyEmDeployItemModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-deploy-item-modal": UmbfyEmDeployItemModalElement;
  }
}
