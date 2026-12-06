import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { AiKeyRingHealth } from "../../api/content-studio-ai-connections.api.js";

/**
 * Explains Data Protection key-ring readiness. Never offers a UI control that sets DurableKeyRingAttested.
 */
@customElement("umbfy-content-studio-data-protection-readiness")
export class ContentStudioDataProtectionReadinessElement extends UmbLitElement {
  @property({ attribute: false })
  health?: AiKeyRingHealth | null;

  @state() private _copied = false;

  #configSnippet(): string {
    return `{
  "UMBFY": {
    "ContentStudio": {
      "Ai": {
        "DurableKeyRingAttested": true,
        "ApplicationName": "your-shared-app-name"
      }
    }
  }
}`;
  }

  async #copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.#configSnippet());
      this._copied = true;
    } catch {
      this._copied = false;
    }
  }

  override render() {
    const health = this.health;
    const allowed = health?.credentialOperationsAllowed === true;
    const state = (health?.state ?? "Unavailable").toString();
    return html`
      <uui-box
        headline=${this.localize.term("contentStudio_dpReadinessTitle")}
        data-testid="cs-dp-readiness">
        <p>${this.localize.term("contentStudio_dpReadinessIntro")}</p>
        <dl class="grid">
          <dt>${this.localize.term("contentStudio_dpReadinessState")}</dt>
          <dd class=${allowed ? "ok" : "warn"}>${state}</dd>
          <dt>${this.localize.term("contentStudio_dpReadinessCredentialOps")}</dt>
          <dd class=${allowed ? "ok" : "warn"}>
            ${allowed
              ? this.localize.term("contentStudio_dpReadinessOpsAllowed")
              : this.localize.term("contentStudio_dpReadinessOpsBlocked")}
          </dd>
          ${health?.message
            ? html`<dt>${this.localize.term("contentStudio_dpReadinessDetail")}</dt>
                <dd class="meta">${health.message}</dd>`
            : nothing}
          ${health?.keyRingFingerprint
            ? html`<dt>${this.localize.term("contentStudio_dpReadinessFingerprint")}</dt>
                <dd class="meta"><code>${health.keyRingFingerprint}</code></dd>`
            : nothing}
        </dl>

        <h3>${this.localize.term("contentStudio_dpReadinessWhyTitle")}</h3>
        <p>${this.localize.term("contentStudio_dpReadinessWhyBody")}</p>

        <h3>${this.localize.term("contentStudio_dpReadinessDistinguishTitle")}</h3>
        <ul>
          <li>${this.localize.term("contentStudio_dpReadinessDistinguishConfig")}</li>
          <li>${this.localize.term("contentStudio_dpReadinessDistinguishAttest")}</li>
          <li>${this.localize.term("contentStudio_dpReadinessDistinguishCanary")}</li>
        </ul>
        <p class="warn" role="status">${this.localize.term("contentStudio_dpReadinessNoCheckbox")}</p>

        <h3>${this.localize.term("contentStudio_dpReadinessGuidanceTitle")}</h3>
        <p>${this.localize.term("contentStudio_dpReadinessGuidanceBody")}</p>
        <pre class="snippet" data-testid="cs-dp-readiness-snippet">${this.#configSnippet()}</pre>
        <uui-button look="secondary" @click=${() => void this.#copy()}
          >${this._copied
            ? this.localize.term("contentStudio_dpReadinessCopied")
            : this.localize.term("contentStudio_dpReadinessCopy")}</uui-button
        >
      </uui-box>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }
    .grid {
      display: grid;
      grid-template-columns: max-content 1fr;
      gap: var(--uui-size-space-2) var(--uui-size-space-4);
    }
    dt {
      font-weight: 600;
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-font-size-small);
    }
    .snippet {
      padding: var(--uui-size-space-4);
      background: var(--uui-color-surface-alt);
      border-radius: var(--uui-border-radius);
      overflow: auto;
      font-size: var(--uui-font-size-small);
    }
    .ok {
      color: var(--uui-color-positive);
    }
    .warn {
      color: var(--uui-color-danger);
    }
  `;
}

export default ContentStudioDataProtectionReadinessElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-data-protection-readiness": ContentStudioDataProtectionReadinessElement;
  }
}
