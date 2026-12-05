import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { BusinessDiscoveryPreflightResult } from "../../api/content-studio-business-discovery.api.js";
import { discoverySharedStyles } from "./discovery-shared.styles.js";

@customElement("umbfy-content-studio-bi-discovery-preflight")
export class ContentStudioBiDiscoveryPreflightElement extends UmbLitElement {
  @property({ attribute: false }) preflight?: BusinessDiscoveryPreflightResult;
  @property({ type: Boolean }) consentAcknowledged = false;
  @property({ type: Boolean }) busy = false;
  @property({ type: Boolean }) disabled = false;

  #fire(name: string, detail?: unknown): void {
    this.dispatchEvent(new CustomEvent(name, { detail, bubbles: true, composed: true }));
  }

  override render() {
    const pf = this.preflight;
    return html`
      <section class="panel">
        <h3>${this.localize.term("contentStudio_biDiscoveryPreflight")}</h3>
        <p class="meta">${this.localize.term("contentStudio_biDiscoveryPreflightHint")}</p>
        <div class="actions">
          <uui-button look="secondary" .disabled=${this.disabled || this.busy} @click=${() => this.#fire("umbfy-bi-discovery-preflight")}
            >${this.localize.term("contentStudio_biDiscoveryRunPreflight")}</uui-button
          >
          <uui-button
            look="primary"
            .disabled=${this.disabled || this.busy || !pf?.canStart || (pf?.requiresConsent && !this.consentAcknowledged)}
            @click=${() => this.#fire("umbfy-bi-discovery-start")}
            >${this.localize.term("contentStudio_biDiscoveryStart")}</uui-button
          >
        </div>
        ${!pf
          ? nothing
          : html`
              <p>
                ${this.localize.term("contentStudio_biDiscoveryCanStart")}:
                <strong>${pf.canStart ? this.localize.term("contentStudio_biKnowledgeYes") : this.localize.term("contentStudio_biKnowledgeNo")}</strong>
              </p>
              <div class="grid">
                <div>
                  <span class="meta">${this.localize.term("contentStudio_biDiscoverySelectedSources")}</span>
                  <p><strong>${pf.selectedSourceCount}</strong></p>
                </div>
                <div>
                  <span class="meta">${this.localize.term("contentStudio_biDiscoveryContextChars")}</span>
                  <p><strong>${pf.estimatedContextChars}</strong></p>
                </div>
                <div>
                  <span class="meta">${this.localize.term("contentStudio_biDiscoveryEstimatedTokens")}</span>
                  <p><strong>${pf.estimatedTokens}</strong></p>
                </div>
                <div>
                  <span class="meta">${this.localize.term("contentStudio_biDiscoveryApplyTarget")}</span>
                  <p>
                    <strong
                      >${pf.applyTarget === "culture"
                        ? `${this.localize.term("contentStudio_biDiscoveryApplyTargetCulture")}${pf.applyTargetCulture ? ` (${pf.applyTargetCulture})` : ""}`
                        : this.localize.term("contentStudio_biDiscoveryApplyTargetGlobal")}</strong
                    >
                  </p>
                </div>
              </div>
              ${pf.destinationHost
                ? html`<p class="meta">
                    ${this.localize.term("contentStudio_aiPreflightHost")}: <strong>${pf.destinationHost}</strong>
                  </p>`
                : nothing}
              ${pf.blockers.length
                ? html`<ul class="warn-list" role="alert">
                    ${pf.blockers.map((b) => html`<li class="warn">${b}</li>`)}
                  </ul>`
                : nothing}
              ${pf.warnings.length
                ? html`<ul class="warn-list">
                    ${pf.warnings.map((w) => html`<li>${w}</li>`)}
                  </ul>`
                : nothing}
              ${pf.excludedSources.length
                ? html`<div>
                    <h4>${this.localize.term("contentStudio_biDiscoveryExcludedSources")}</h4>
                    <ul class="meta-list">
                      ${pf.excludedSources.map((e) => html`<li>${e.reason}</li>`)}
                    </ul>
                  </div>`
                : nothing}
              ${pf.requiresConsent
                ? html`<div>
                    <p class="meta">${this.localize.term("contentStudio_biDiscoveryConsentRequired")}</p>
                    ${pf.consentCategoriesRequired.length
                      ? html`<ul class="meta-list">
                          ${pf.consentCategoriesRequired.map((c) => html`<li>${c}</li>`)}
                        </ul>`
                      : nothing}
                    <label class="check">
                      <uui-checkbox
                        .checked=${this.consentAcknowledged}
                        .disabled=${this.disabled}
                        @change=${(e: Event) =>
                          this.#fire("umbfy-bi-discovery-consent-change", {
                            checked: (e.target as HTMLInputElement).checked,
                          })}
                        >${this.localize.term("contentStudio_biDiscoveryConsentAcknowledge")}</uui-checkbox
                      >
                    </label>
                  </div>`
                : nothing}
              ${!pf.canStart
                ? html`<p class="warn" role="status">${this.localize.term("contentStudio_biDiscoveryCannotStart")}</p>`
                : nothing}
            `}
      </section>
    `;
  }

  static override styles = [discoverySharedStyles];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-discovery-preflight": ContentStudioBiDiscoveryPreflightElement;
  }
}