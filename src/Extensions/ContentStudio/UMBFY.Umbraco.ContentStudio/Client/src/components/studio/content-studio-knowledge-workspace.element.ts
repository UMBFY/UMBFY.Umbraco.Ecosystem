import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { CONTENT_STUDIO_SECTION_PATH } from "../../constants.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type StudioSnapshot,
} from "../../context/content-studio-studio.context.js";
import type { BiKnowledgeNotifyDetail } from "../content-studio-bi-knowledge.element.js";
import {
  resolveCultureSelectionState,
  studioCultureFilterFromSelection,
} from "./studio-destination.shared.js";
import "../content-studio-bi-knowledge.element.js";

/**
 * Studio Knowledge destination: website + culture scoped knowledge for the assigned profile.
 * A shared business profile assigned to multiple websites must not leak cross-site sources.
 */
@customElement("umbfy-content-studio-knowledge-workspace")
export class ContentStudioKnowledgeWorkspaceElement extends UmbLitElement {
  @state()
  private _snapshot?: StudioSnapshot;

  @state()
  private _knowledgeActive = false;

  @state()
  private _statusMessage?: string;

  #bindKey = "";

  constructor() {
    super();
    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      if (!ctx) return;
      this.observe(ctx.snapshot, (snapshot) => {
        this._snapshot = snapshot;
        this.#syncKnowledgeBinding(snapshot);
      });
    });
  }

  #syncKnowledgeBinding(snapshot: StudioSnapshot): void {
    const profileId = snapshot.assignedProfile?.id ?? "";
    const site = snapshot.selectedSiteRootKey ?? "";
    const cultureState = resolveCultureSelectionState(snapshot);
    const key = `${snapshot.generation}|${profileId}|${site}|${cultureState}|${snapshot.selectedCulture ?? ""}`;
    if (key === this.#bindKey) return;
    this.#bindKey = key;
    this._knowledgeActive = false;
    this._statusMessage = undefined;
    if (!profileId || snapshot.loading || snapshot.profilesFailed) return;
    if (snapshot.websitesFailed || !site) return;
    if (cultureState === "unresolved") return;
    queueMicrotask(() => {
      if (this.#bindKey !== key) return;
      this._knowledgeActive = true;
    });
  }

  #businessHref(): string {
    return `${CONTENT_STUDIO_SECTION_PATH}/view/business-brand`;
  }

  #onKnowledgeNotify(e: Event): void {
    const detail = (e as CustomEvent<BiKnowledgeNotifyDetail>).detail;
    if (!detail) return;
    if (detail.kind === "message" || detail.kind === "validation" || detail.kind === "failed" || detail.kind === "forbidden") {
      this._statusMessage = detail.text;
    }
  }

  override render() {
    const snap = this._snapshot;
    return html`
      <div class="page" data-testid="cs-knowledge-workspace">
        <header class="header">
          <h1>${this.localize.term("contentStudio_knowledgeWorkspaceTitle")}</h1>
          <p>${this.localize.term("contentStudio_knowledgeWorkspaceTagline")}</p>
        </header>

        ${!snap || snap.loading
          ? html`<uui-loader></uui-loader>`
          : snap.profilesFailed
            ? this.#renderUnavailable()
            : snap.websitesFailed
              ? this.#renderWebsiteUnavailable()
              : !snap.selectedSiteRootKey
                ? this.#renderNeedsWebsite()
                : resolveCultureSelectionState(snap) === "unresolved"
                  ? this.#renderCultureUnavailable()
                  : !snap.assignedProfile
                    ? this.#renderNeedsProfile()
                    : this.#renderAssigned(snap)}
      </div>
    `;
  }

  #renderUnavailable() {
    return html`
      <uui-box>
        <p>${this.localize.term("contentStudio_studioProfileUnavailable")}</p>
      </uui-box>
    `;
  }

  #renderWebsiteUnavailable() {
    return html`
      <uui-box>
        <p data-testid="cs-knowledge-website-failed">${this.localize.term("contentStudio_knowledgeWebsiteFailed")}</p>
      </uui-box>
    `;
  }

  #renderCultureUnavailable() {
    return html`
      <uui-box>
        <p data-testid="cs-knowledge-culture-failed">${this.localize.term("contentStudio_knowledgeCultureFailed")}</p>
      </uui-box>
    `;
  }

  #renderNeedsWebsite() {
    return html`
      <uui-box>
        <p data-testid="cs-knowledge-needs-website">${this.localize.term("contentStudio_knowledgeNeedsWebsite")}</p>
      </uui-box>
    `;
  }

  #renderNeedsProfile() {
    return html`
      <uui-box headline=${this.localize.term("contentStudio_knowledgeNeedsProfileTitle")}>
        <p>${this.localize.term("contentStudio_knowledgeNeedsProfileBody")}</p>
        <a href=${this.#businessHref()}>${this.localize.term("contentStudio_knowledgeOpenBusiness")}</a>
      </uui-box>
    `;
  }

  #renderAssigned(snap: StudioSnapshot) {
    const profile = snap.assignedProfile!;
    const siteName = snap.selectedWebsite?.name ?? this.localize.term("contentStudio_studioWebsiteEmpty");
    const cultureState = resolveCultureSelectionState(snap);
    const cultureFilter = studioCultureFilterFromSelection(cultureState, snap.selectedCulture);
    const cultureLabel =
      cultureState === "invariant"
        ? this.localize.term("contentStudio_studioCultureEmpty")
        : snap.selectedCulture || this.localize.term("contentStudio_studioCultureEmpty");
    return html`
      <section class="profile-meta" aria-label=${this.localize.term("contentStudio_studioBusinessProfile")}>
        <strong>${profile.displayName}</strong>
        <span data-testid="cs-knowledge-scope-site">${siteName}</span>
        <span data-testid="cs-knowledge-scope-culture">${cultureLabel}</span>
      </section>

      ${this._statusMessage
        ? html`<div class="banner" role="status">${this._statusMessage}</div>`
        : nothing}

      <umbfy-content-studio-bi-knowledge
        .profileId=${profile.id}
        .canManage=${snap.capabilities.canManageKnowledgeSources}
        .documentPickerAvailable=${true}
        .active=${this._knowledgeActive}
        .languages=${snap.cultures}
        .assignments=${profile.assignments ?? []}
        .lockScope=${true}
        .preferredSiteRootKey=${snap.selectedSiteRootKey ?? ""}
        .preferredCulture=${snap.selectedCulture ?? ""}
        .cultureFilter=${cultureFilter}
        @umbfy-bi-knowledge-notify=${(e: Event) => this.#onKnowledgeNotify(e)}
      ></umbfy-content-studio-bi-knowledge>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }

      .page {
        padding: var(--uui-size-space-6);
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-5);
      }

      .header h1 {
        margin: 0;
        font-size: var(--uui-type-h3-size);
      }

      .header p {
        margin: var(--uui-size-space-2) 0 0;
        color: var(--uui-color-text-alt);
      }

      .profile-meta {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        align-items: baseline;
        color: var(--uui-color-text-alt);
      }

      .profile-meta strong {
        color: var(--uui-color-text);
      }

      .banner {
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border: 1px solid var(--uui-color-divider-standalone);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
      }

      a {
        color: var(--uui-color-interactive);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-knowledge-workspace": ContentStudioKnowledgeWorkspaceElement;
  }
}

export default ContentStudioKnowledgeWorkspaceElement;
export { ContentStudioKnowledgeWorkspaceElement as element };
