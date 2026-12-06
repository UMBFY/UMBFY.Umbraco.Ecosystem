import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { BusinessDiscoveryProposalView } from "../../api/content-studio-business-discovery.api.js";
import { discoveryFieldLabel, discoveryProposalStateLabel, discoveryReviewStatusLabel } from "./discovery-display.helpers.js";
import { discoverySharedStyles } from "./discovery-shared.styles.js";

@customElement("umbfy-content-studio-bi-discovery-apply-result")
export class ContentStudioBiDiscoveryApplyResultElement extends UmbLitElement {
  @property({ attribute: false }) proposal?: BusinessDiscoveryProposalView;

  override render() {
    const proposal = this.proposal;
    if (!proposal || proposal.state !== "Applied") return nothing;

    const applied = proposal.suggestions.filter((s) => s.reviewStatus === "Applied").length;
    const failed = proposal.suggestions.filter((s) => s.reviewStatus === "Failed").length;
    const rejected = proposal.suggestions.filter((s) => s.reviewStatus === "Rejected").length;

    return html`
      <uui-box headline=${this.localize.term("contentStudio_biDiscoveryApplyResult")}>
        <p class="ok" role="status">${this.localize.term("contentStudio_biDiscoveryApplyDone")}</p>
        <p class="meta">
          ${this.localize.term("contentStudio_biStatus")}:
          <strong>${discoveryProposalStateLabel((t) => this.localize.term(t), proposal.state)}</strong>
        </p>
        <ul class="meta-list">
          <li>${this.localize.term("contentStudio_biDiscoveryAppliedCount")}: <strong>${applied}</strong></li>
          <li>${this.localize.term("contentStudio_biDiscoveryFailedCount")}: <strong>${failed}</strong></li>
          <li>${this.localize.term("contentStudio_biDiscoveryRejectedCount")}: <strong>${rejected}</strong></li>
        </ul>
        ${failed
          ? html`<section>
              <h3>${this.localize.term("contentStudio_biDiscoveryFailedItems")}</h3>
              <ul class="meta-list">
                ${proposal.suggestions
                  .filter((s) => s.reviewStatus === "Failed")
                  .map(
                    (s) => html`<li>
                      <strong>${discoveryFieldLabel((t) => this.localize.term(t), s.fieldPath)}</strong> —
                      ${discoveryReviewStatusLabel((t) => this.localize.term(t), s.reviewStatus)}
                    </li>`,
                  )}
              </ul>
              <uui-button
                look="secondary"
                data-testid="cs-discovery-reconcile"
                @click=${() =>
                  this.dispatchEvent(
                    new CustomEvent("umbfy-bi-discovery-reconcile", {
                      detail: { proposalId: proposal.id, expectedRevision: proposal.revision },
                      bubbles: true,
                      composed: true,
                    }),
                  )}
                >${this.localize.term("contentStudio_statusRetry")}</uui-button
              >
            </section>`
          : nothing}
      </uui-box>
    `;
  }

  static override styles = [discoverySharedStyles];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-discovery-apply-result": ContentStudioBiDiscoveryApplyResultElement;
  }
}