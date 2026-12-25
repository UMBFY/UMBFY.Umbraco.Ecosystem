import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { AiKeyRingHealth } from "../../api/content-studio-ai-connections.api.js";

type PlatformId =
  | "localWindows"
  | "windowsIis"
  | "sharedHosting"
  | "linux"
  | "docker"
  | "azure"
  | "multiNode";

type KeyRingStateId = "NotAttested" | "Healthy" | "CanaryUnreadable" | "Unavailable";

const PLATFORMS: { id: PlatformId; titleKey: string; bodyKey: string }[] = [
  {
    id: "localWindows",
    titleKey: "contentStudio_dpReadinessPlatformLocalWindows",
    bodyKey: "contentStudio_dpReadinessPlatformLocalWindowsBody",
  },
  {
    id: "windowsIis",
    titleKey: "contentStudio_dpReadinessPlatformWindowsIis",
    bodyKey: "contentStudio_dpReadinessPlatformWindowsIisBody",
  },
  {
    id: "sharedHosting",
    titleKey: "contentStudio_dpReadinessPlatformSharedHosting",
    bodyKey: "contentStudio_dpReadinessPlatformSharedHostingBody",
  },
  {
    id: "linux",
    titleKey: "contentStudio_dpReadinessPlatformLinux",
    bodyKey: "contentStudio_dpReadinessPlatformLinuxBody",
  },
  {
    id: "docker",
    titleKey: "contentStudio_dpReadinessPlatformDocker",
    bodyKey: "contentStudio_dpReadinessPlatformDockerBody",
  },
  {
    id: "azure",
    titleKey: "contentStudio_dpReadinessPlatformAzure",
    bodyKey: "contentStudio_dpReadinessPlatformAzureBody",
  },
  {
    id: "multiNode",
    titleKey: "contentStudio_dpReadinessPlatformMultiNode",
    bodyKey: "contentStudio_dpReadinessPlatformMultiNodeBody",
  },
];

/**
 * Explains Data Protection key-ring readiness. Never offers a UI control that sets DurableKeyRingAttested.
 * Never exposes secrets. Never recommends deleting keys/canary as routine repair.
 */
@customElement("umbfy-content-studio-data-protection-readiness")
export class ContentStudioDataProtectionReadinessElement extends UmbLitElement {
  @property({ attribute: false })
  health?: AiKeyRingHealth | null;

  /** Shows the full guidance even when nothing is wrong. */
  @property({ type: Boolean })
  expanded = false;

  @state() private _open = false;
  @state() private _copiedSnippet = false;
  @state() private _copiedPlatform?: PlatformId;
  @state() private _openPlatforms = new Set<PlatformId>();

  #normalizeState(raw: string | undefined | null): KeyRingStateId {
    const value = (raw ?? "Unavailable").toString().trim();
    switch (value.toLowerCase()) {
      case "notattested":
        return "NotAttested";
      case "healthy":
        return "Healthy";
      case "canaryunreadable":
        return "CanaryUnreadable";
      default:
        return "Unavailable";
    }
  }

  #stateLabelKey(state: KeyRingStateId): string {
    switch (state) {
      case "NotAttested":
        return "contentStudio_dpReadinessStateNotAttested";
      case "Healthy":
        return "contentStudio_dpReadinessStateHealthy";
      case "CanaryUnreadable":
        return "contentStudio_dpReadinessStateCanaryUnreadable";
      default:
        return "contentStudio_dpReadinessStateUnavailable";
    }
  }

  #remediationKey(state: KeyRingStateId): string {
    switch (state) {
      case "NotAttested":
        return "contentStudio_dpReadinessRemediationNotAttested";
      case "Healthy":
        return "contentStudio_dpReadinessRemediationHealthy";
      case "CanaryUnreadable":
        return "contentStudio_dpReadinessRemediationCanaryUnreadable";
      default:
        return "contentStudio_dpReadinessRemediationUnavailable";
    }
  }

  #attestationSnippet(): string {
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

  #programCsSnippet(): string {
    return `// Standalone Umbraco — configure before CreateUmbracoBuilder()
builder.Services.AddDataProtection()
    .SetApplicationName("contoso-website")
    .PersistKeysToFileSystem(new DirectoryInfo(@"\\\\fileserver\\\\keys\\\\contoso-website"))
    .ProtectKeysWithCertificate(certificate);`;
  }

  #platformSnippet(id: PlatformId): string {
    switch (id) {
      case "localWindows":
        return `builder.Services.AddDataProtection()
    .SetApplicationName("contoso-dev")
    .PersistKeysToFileSystem(new DirectoryInfo(@"C:\\\\umbraco-keys\\\\contoso-dev"))
    .ProtectKeysWithDpapi();`;
      case "windowsIis":
        return `builder.Services.AddDataProtection()
    .SetApplicationName("contoso-website")
    .PersistKeysToFileSystem(new DirectoryInfo(@"D:\\\\umbraco-keys\\\\contoso-website"))
    .ProtectKeysWithCertificate(certificate);`;
      case "sharedHosting":
        return `// Confirm a durable writable store with your host before attesting.
builder.Services.AddDataProtection()
    .SetApplicationName("contoso-website")
    .PersistKeysToFileSystem(new DirectoryInfo(durableKeysPath));`;
      case "linux":
        return `builder.Services.AddDataProtection()
    .SetApplicationName("contoso-website")
    .PersistKeysToFileSystem(new DirectoryInfo("/var/umbraco-keys/contoso-website"))
    .ProtectKeysWithCertificate(certificate);`;
      case "docker":
        return `// Mount a persistent volume — never attest default container profile storage.
builder.Services.AddDataProtection()
    .SetApplicationName("contoso-website")
    .PersistKeysToFileSystem(new DirectoryInfo("/mnt/keys/contoso-website"))
    .ProtectKeysWithCertificate(certificate);`;
      case "azure":
        return `builder.Services.AddDataProtection()
    .SetApplicationName("contoso-website")
    .PersistKeysToAzureBlobStorage(blobSasUriOrClient, "keys-container", "contoso-website")
    .ProtectKeysWithAzureKeyVault(keyIdentifier, tokenCredential);`;
      case "multiNode":
        return `// Same store + SetApplicationName on every node before attestation.
builder.Services.AddDataProtection()
    .SetApplicationName("contoso-website")
    .PersistKeysToFileSystem(new DirectoryInfo(@"\\\\fileserver\\\\keys\\\\contoso-website"))
    .ProtectKeysWithCertificate(sharedCertificate);`;
    }
  }

  async #copyText(text: string, mark: "snippet" | PlatformId): Promise<void> {
    try {
      await navigator.clipboard.writeText(text);
      if (mark === "snippet") {
        this._copiedSnippet = true;
        this._copiedPlatform = undefined;
      } else {
        this._copiedPlatform = mark;
        this._copiedSnippet = false;
      }
    } catch {
      this._copiedSnippet = false;
      this._copiedPlatform = undefined;
    }
  }

  #togglePlatform(id: PlatformId): void {
    const next = new Set(this._openPlatforms);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this._openPlatforms = next;
  }

  override render() {
    const health = this.health;
    const allowed = health?.credentialOperationsAllowed === true;
    const state = this.#normalizeState(health?.state);
    const stateOk = state === "Healthy" && allowed;
    if (stateOk && !this.expanded && !this._open) {
      return html`<p class="summary" data-testid="cs-dp-readiness">
        <span class="ok" data-testid="cs-dp-readiness-state">✓ ${this.localize.term("contentStudio_dpReadinessSummaryOk")}</span>
        <uui-button look="placeholder" compact @click=${() => (this._open = true)}
          >${this.localize.term("contentStudio_dpReadinessDetails")}</uui-button
        >
      </p>`;
    }
    return html`
      <uui-box
        headline=${this.localize.term("contentStudio_dpReadinessTitle")}
        data-testid="cs-dp-readiness">
        <p>${this.localize.term("contentStudio_dpReadinessIntro")}</p>
        <dl class="grid">
          <dt>${this.localize.term("contentStudio_dpReadinessState")}</dt>
          <dd class=${stateOk ? "ok" : "warn"} data-testid="cs-dp-readiness-state">
            <span>${this.localize.term(this.#stateLabelKey(state))}</span>
            <span class="meta"> (${state})</span>
          </dd>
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
        <p class=${stateOk ? "ok" : "warn"} role="status" data-testid="cs-dp-readiness-remediation">
          ${this.localize.term(this.#remediationKey(state))}
        </p>

        <h3>${this.localize.term("contentStudio_dpReadinessDistinguishTitle")}</h3>
        <ul>
          <li>${this.localize.term("contentStudio_dpReadinessDistinguishConfig")}</li>
          <li>${this.localize.term("contentStudio_dpReadinessDistinguishAttest")}</li>
          <li>${this.localize.term("contentStudio_dpReadinessDistinguishCanary")}</li>
        </ul>
        <p class="warn" role="status">${this.localize.term("contentStudio_dpReadinessNoCheckbox")}</p>
        <p class="warn" role="status">${this.localize.term("contentStudio_dpReadinessNoDeleteKeys")}</p>

        <h3>${this.localize.term("contentStudio_dpReadinessHostTitle")}</h3>
        <ul>
          <li>${this.localize.term("contentStudio_dpReadinessHostValidation")}</li>
          <li>${this.localize.term("contentStudio_dpReadinessHostStandalone")}</li>
        </ul>
        <pre class="snippet" data-testid="cs-dp-readiness-program">${this.#programCsSnippet()}</pre>
        <uui-button look="secondary" @click=${() => void this.#copyText(this.#programCsSnippet(), "snippet")}
          >${this._copiedSnippet
            ? this.localize.term("contentStudio_dpReadinessCopied")
            : this.localize.term("contentStudio_dpReadinessCopy")}</uui-button
        >

        <h3>${this.localize.term("contentStudio_dpReadinessRestartTitle")}</h3>
        <p>${this.localize.term("contentStudio_dpReadinessRestartBody")}</p>

        <h3>${this.localize.term("contentStudio_dpReadinessGuidanceTitle")}</h3>
        <p>${this.localize.term("contentStudio_dpReadinessGuidanceBody")}</p>
        <pre class="snippet" data-testid="cs-dp-readiness-snippet">${this.#attestationSnippet()}</pre>
        <uui-button look="secondary" @click=${() => void this.#copyText(this.#attestationSnippet(), "snippet")}
          >${this._copiedSnippet
            ? this.localize.term("contentStudio_dpReadinessCopied")
            : this.localize.term("contentStudio_dpReadinessCopy")}</uui-button
        >

        <div class="platforms" data-testid="cs-dp-readiness-platforms">
          ${PLATFORMS.map((platform) => {
            const open = this._openPlatforms.has(platform.id);
            return html`<details
              class="platform"
              ?open=${open}
              @toggle=${(e: Event) => {
                const el = e.target as HTMLDetailsElement;
                const next = new Set(this._openPlatforms);
                if (el.open) next.add(platform.id);
                else next.delete(platform.id);
                this._openPlatforms = next;
              }}
            >
              <summary>
                <button type="button" class="summary-btn" @click=${(e: Event) => {
                  e.preventDefault();
                  this.#togglePlatform(platform.id);
                }}>
                  ${this.localize.term(platform.titleKey)}
                  <span class="meta"
                    >${open
                      ? this.localize.term("contentStudio_dpReadinessCollapseHide")
                      : this.localize.term("contentStudio_dpReadinessCollapseShow")}</span
                  >
                </button>
              </summary>
              <p>${this.localize.term(platform.bodyKey)}</p>
              <pre class="snippet">${this.#platformSnippet(platform.id)}</pre>
              <uui-button
                look="secondary"
                @click=${() => void this.#copyText(this.#platformSnippet(platform.id), platform.id)}
                >${this._copiedPlatform === platform.id
                  ? this.localize.term("contentStudio_dpReadinessCopied")
                  : this.localize.term("contentStudio_dpReadinessCopy")}</uui-button
              >
            </details>`;
          })}
        </div>
      </uui-box>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }
    .summary {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      margin: 0;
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
      font-size: var(--uui-type-small-size);
    }
    .snippet {
      padding: var(--uui-size-space-4);
      background: var(--uui-color-surface-alt);
      border-radius: var(--uui-border-radius);
      overflow: auto;
      font-size: var(--uui-type-small-size);
      white-space: pre-wrap;
    }
    .ok {
      color: var(--uui-color-positive);
    }
    .warn {
      color: var(--uui-color-danger);
    }
    .platforms {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
      margin-top: var(--uui-size-space-4);
    }
    .platform {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-3);
      background: var(--uui-color-surface);
    }
    .platform summary {
      list-style: none;
    }
    .platform summary::-webkit-details-marker {
      display: none;
    }
    .summary-btn {
      display: flex;
      width: 100%;
      justify-content: space-between;
      gap: var(--uui-size-space-3);
      align-items: center;
      background: transparent;
      border: 0;
      padding: 0;
      color: inherit;
      font: inherit;
      cursor: pointer;
      text-align: left;
    }
  `;
}

export default ContentStudioDataProtectionReadinessElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-data-protection-readiness": ContentStudioDataProtectionReadinessElement;
  }
}
