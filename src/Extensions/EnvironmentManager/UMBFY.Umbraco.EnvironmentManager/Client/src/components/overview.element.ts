import { css, html, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { describeConnectionStatus, fetchEnvironments, fetchSafetyStatus, type EnvironmentDto, type EnvironmentSafetyDto } from "../api/environments.api.js";
import { fetchDriftSummary, type DriftSummaryDto } from "../api/drift.api.js";

@customElement("umbfy-environment-manager-overview")
export class UmbfyEnvironmentManagerOverviewElement extends UmbLitElement {
  @state() private _safety?: EnvironmentSafetyDto;
  @state() private _items: EnvironmentDto[] = [];
  @state() private _drift: Record<string, DriftSummaryDto | null> = {};
  @state() private _error = false;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  async #load(): Promise<void> {
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }
      const getConfig = async () => auth.getOpenApiConfiguration();
      this._safety = await fetchSafetyStatus(getConfig);
      const envs = await fetchEnvironments(getConfig);
      this._items = envs.items;
      const drift: Record<string, DriftSummaryDto | null> = {};
      await Promise.all(
        envs.items.map(async (item) => {
          try {
            drift[item.id] = await fetchDriftSummary(getConfig, item.id);
          } catch {
            drift[item.id] = null;
          }
        }),
      );
      this._drift = drift;
      this._error = false;
    } catch {
      this._error = true;
      this._safety = undefined;
      this._items = [];
    }
  }

  override render() {
    return html`
      <section class="shell">
        <header>
          <h1>${this.localize.term("environmentManager_overviewTitle")}</h1>
          <p>${this.localize.term("environmentManager_overviewSubtitle")}</p>
        </header>
        <p class="body">${this.localize.term("environmentManager_overviewBody")}</p>
        ${this._error
          ? html`<p class="muted">${this.localize.term("environmentManager_environmentsError")}</p>`
          : this._safety
            ? html`
                <div class="safety" data-testid="safety-status">
                  <strong>${this.localize.term("environmentManager_safetyDenied")}</strong>
                  <p>${this._safety.denialReason}</p>
                  <p class="pipeline">${this._safety.pipeline}</p>
                </div>
                <ul>
                  ${repeat(
                    this._items,
                    (item) => item.id,
                    (item) => {
                      const d = this._drift[item.id];
                      return html`
                        <li>
                          <strong>${item.name}</strong>
                          <span class="meta">Connection: ${describeConnectionStatus(item.connectionStatus)}</span>
                          <span class="meta"
                            >${this.localize.term("environmentManager_driftStatus")}:
                            ${d?.baselineSnapshotId
                              ? `${d.status}${d.active ? ` · ${d.active} findings` : ""}`
                              : this.localize.term("environmentManager_driftNoBaseline")}</span
                          >
                        </li>
                      `;
                    },
                  )}
                </ul>
              `
            : html`<p class="muted">…</p>`}
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
      color: var(--uui-color-text);
    }
    .shell {
      max-width: 52rem;
      display: grid;
      gap: var(--uui-size-space-5);
    }
    h1 {
      margin: 0 0 var(--uui-size-space-2);
      font-size: var(--uui-type-h3-size);
    }
    p {
      margin: 0;
      line-height: 1.5;
    }
    .body,
    .muted {
      color: var(--uui-color-text-alt);
    }
    .safety {
      border-left: 3px solid var(--uui-color-border-emphasis);
      padding-left: var(--uui-size-space-4);
      display: grid;
      gap: var(--uui-size-space-2);
    }
    .pipeline {
      font-size: 0.9rem;
    }
    ul {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-3);
    }
    li {
      border: 1px solid var(--uui-color-border);
      padding: var(--uui-size-space-4);
      display: grid;
      gap: 0.25rem;
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: 0.9rem;
    }
  `;
}

export default UmbfyEnvironmentManagerOverviewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-overview": UmbfyEnvironmentManagerOverviewElement;
  }
}
