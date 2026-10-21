import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMBFY_EM_LEGACY_REDIRECTS, UMBFY_EM_SECTION_PATH } from "../constants.js";

function pathSegment(): string {
  const parts = globalThis.location.pathname.split("/").filter(Boolean);
  const viewIdx = parts.lastIndexOf("view");
  if (viewIdx >= 0 && parts[viewIdx + 1]) {
    return parts[viewIdx + 1];
  }
  return "";
}

/**
 * Thin compatibility view for retired primary nav destinations.
 * Preserves bookmarked pathnames by forwarding to the consolidated workspace.
 */
@customElement("umbfy-environment-manager-legacy-redirect")
export class UmbfyEnvironmentManagerLegacyRedirectElement extends UmbLitElement {
  override connectedCallback(): void {
    super.connectedCallback();
    const from = pathSegment();
    const target = UMBFY_EM_LEGACY_REDIRECTS[from] ?? "overview";
    const href = `${UMBFY_EM_SECTION_PATH}/view/${target}`;
    queueMicrotask(() => {
      const a = this.renderRoot.querySelector<HTMLAnchorElement>("a[data-redirect]");
      a?.click();
      if (!a) {
        globalThis.location.href = `/${href}`.replace(/^\/+/, "/");
      }
    });
  }

  override render() {
    const from = pathSegment();
    const target = UMBFY_EM_LEGACY_REDIRECTS[from] ?? "overview";
    const href = `${UMBFY_EM_SECTION_PATH}/view/${target}`;
    return html`
      <section class="wrap" role="status">
        <p>This destination moved. Redirecting to <strong>${target}</strong>…</p>
        <a data-redirect href=${href}>Continue</a>
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .wrap {
      display: grid;
      gap: var(--uui-size-space-3);
      max-width: 32rem;
    }
    p {
      margin: 0;
      color: var(--uui-color-text-alt);
    }
  `;
}

export default UmbfyEnvironmentManagerLegacyRedirectElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-legacy-redirect": UmbfyEnvironmentManagerLegacyRedirectElement;
  }
}
