import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type StudioSnapshot,
} from "../context/content-studio-studio.context.js";

@customElement("umbfy-content-studio-studio-toolbar")
export class ContentStudioStudioToolbarElement extends UmbLitElement {
  @property({ attribute: false })
  snapshot?: StudioSnapshot;

  async #onSiteChange(event: Event): Promise<void> {
    const value = (event.target as HTMLSelectElement).value || undefined;
    const ctx = await this.getContext(CONTENT_STUDIO_STUDIO_CONTEXT);
    await ctx?.selectWebsite(value);
  }

  async #onCultureChange(event: Event): Promise<void> {
    const value = (event.target as HTMLSelectElement).value || undefined;
    const ctx = await this.getContext(CONTENT_STUDIO_STUDIO_CONTEXT);
    await ctx?.selectCulture(value);
  }

  #websiteLabel(option: { name: string; path?: string }): string {
    return option.path ? `${option.name} (${option.path})` : option.name;
  }

  override render() {
    const snap = this.snapshot;
    if (!snap) {
      return html`<div class="toolbar loading">${this.localize.term("contentStudio_statusLoading")}</div>`;
    }

    return html`
      <div class="toolbar" data-testid="cs-studio-toolbar">
        <label class="field">
          <span>${this.localize.term("contentStudio_studioWebsite")}</span>
          <select
            .value=${snap.selectedSiteRootKey ?? ""}
            ?disabled=${snap.loading || snap.websites.length === 0}
            @change=${this.#onSiteChange}
            data-testid="cs-studio-website"
          >
            ${snap.websites.length === 0
              ? html`<option value="">
                  ${snap.websitesFailed
                    ? this.localize.term("contentStudio_studioWebsiteFailed")
                    : this.localize.term("contentStudio_studioWebsiteEmpty")}
                </option>`
              : snap.websites.map(
                  (site) => html`
                    <option value=${site.key} ?selected=${site.key === snap.selectedSiteRootKey}>
                      ${this.#websiteLabel(site)}
                    </option>
                  `,
                )}
          </select>
        </label>

        <label class="field">
          <span>${this.localize.term("contentStudio_studioCulture")}</span>
          <select
            .value=${snap.selectedCulture ?? ""}
            ?disabled=${snap.loading || snap.cultures.length === 0}
            @change=${this.#onCultureChange}
            data-testid="cs-studio-culture"
          >
            ${snap.cultures.length === 0
              ? html`<option value="">
                  ${snap.culturesFailed
                    ? this.localize.term("contentStudio_studioCultureFailed")
                    : this.localize.term("contentStudio_studioCultureEmpty")}
                </option>`
              : snap.cultures.map(
                  (culture) => html`
                    <option value=${culture.isoCode} ?selected=${culture.isoCode === snap.selectedCulture}>
                      ${culture.name} (${culture.isoCode})
                    </option>
                  `,
                )}
          </select>
        </label>

        <div class="status" aria-live="polite">
          ${snap.loading
            ? html`<uui-loader-circle></uui-loader-circle>`
            : nothing}
          <span
            class="pill ${snap.aiConnectionsFailed ? "muted" : snap.aiReady ? "ok" : "warn"}"
          >
            ${snap.aiConnectionsFailed
              ? this.localize.term("contentStudio_studioAiUnavailable")
              : snap.aiReady
                ? this.localize.term("contentStudio_studioAiReady")
                : this.localize.term("contentStudio_studioAiNotReady")}
          </span>
          <span
            class="pill ${snap.profilesFailed ? "muted" : snap.assignedProfile ? "ok" : "muted"}"
          >
            ${snap.profilesFailed
              ? this.localize.term("contentStudio_studioProfileUnavailable")
              : snap.assignedProfile
                ? this.localize.term(
                    "contentStudio_studioProfileAssigned",
                    snap.assignedProfile.displayName,
                  )
                : this.localize.term("contentStudio_studioProfileMissing")}
          </span>
        </div>
      </div>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }

      .toolbar {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-4);
        align-items: end;
        padding: var(--uui-size-space-4) var(--uui-size-space-5);
        border-bottom: 1px solid var(--uui-color-divider-standalone);
        background: var(--uui-color-surface);
      }

      .field {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
        min-width: 180px;
      }

      .field span {
        font-size: var(--uui-font-size-1);
        color: var(--uui-color-text-alt);
        font-weight: 600;
      }

      select {
        min-height: 36px;
        padding: 0 var(--uui-size-space-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: var(--uui-color-text);
      }

      .status {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
        margin-left: auto;
      }

      .pill {
        display: inline-flex;
        align-items: center;
        padding: 2px 10px;
        border-radius: var(--uui-border-radius);
        font-size: var(--uui-font-size-1);
        border: 1px solid var(--uui-color-divider-standalone);
        background: var(--uui-color-surface-alt, var(--uui-color-surface));
      }

      .pill.ok {
        border-color: var(--uui-color-positive-standalone, var(--uui-color-border));
      }

      .pill.warn {
        border-color: var(--uui-color-warning-standalone, var(--uui-color-border));
      }

      .pill.muted {
        color: var(--uui-color-text-alt);
      }

      .loading {
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-studio-toolbar": ContentStudioStudioToolbarElement;
  }
}

export default ContentStudioStudioToolbarElement;
export { ContentStudioStudioToolbarElement as element };
