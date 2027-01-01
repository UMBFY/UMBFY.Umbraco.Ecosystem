import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  fetchGettingStarted,
  HELP_TOPICS,
  nextStep,
  progressLabel,
  progressPercent,
  stepHref,
  type GettingStartedStatus,
  type GettingStartedStep,
  type GettingStartedWebsite,
} from "../api/getting-started.api.js";
import {
  confirmDelete,
  fetchDeleteImpact,
  fetchShowcaseStatus,
  installShowcase,
  removeShowcase,
  type DeleteImpact,
  type ShowcaseStatus,
} from "../api/starter-sites.api.js";

/**
 * "Getting Started" dashboard (Content section, SK v1 #267): a setup checklist per website, read from the
 * website's content, plus a Help guide. Nothing is forced or stored: it is a tab editors can reopen any time,
 * and each step opens the editor where the work is done.
 */
@customElement("umbfy-sk-getting-started")
export class UmbfyGettingStartedElement extends UmbLitElement {
  @state() private _status?: GettingStartedStatus;
  @state() private _loadError = false;
  @state() private _loading = false;
  @state() private _openHelp = new Set<string>();

  /** Phase 2: the Component Showcase, per website. Nothing is installed unless someone asks for it here. */
  @state() private _showcase = new Map<string, ShowcaseStatus>();
  @state() private _showcaseBusy?: string;
  @state() private _showcaseMessage = new Map<string, string>();

  /** Removal deletes content, so it is asked for twice: this holds the website waiting on the second click. */
  @state() private _showcaseConfirm?: string;

  /** What Content Guard's Safe Delete wants the person to know before the showcase goes; null when it has nothing. */
  @state() private _showcaseImpact: DeleteImpact | null = null;

  #getConfig?: StarterKitAuthConfigProvider;

  override async connectedCallback(): Promise<void> {
    super.connectedCallback();
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("No auth context");
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      await this.#load();
    } catch {
      this._loadError = true;
    }
  }

  async #load(): Promise<void> {
    if (!this.#getConfig) return;
    this._loading = true;
    try {
      this._status = await fetchGettingStarted(this.#getConfig);
      this._loadError = false;
      await this.#loadShowcase();
    } catch {
      this._loadError = true;
    } finally {
      this._loading = false;
    }
  }

  async #loadShowcase(): Promise<void> {
    if (!this.#getConfig || !this._status) return;
    const next = new Map<string, ShowcaseStatus>();
    await Promise.all(
      this._status.websites.map(async (site) => {
        try {
          next.set(site.homeKey, await fetchShowcaseStatus(this.#getConfig!, site.homeKey));
        } catch {
          // A website whose status cannot be read simply shows no showcase panel.
        }
      }),
    );
    this._showcase = next;
  }

  async #askRemoval(homeKey: string): Promise<void> {
    const rootKey = this._showcase.get(homeKey)?.rootKey;
    this._showcaseBusy = homeKey;
    this._showcaseImpact = this.#getConfig && rootKey ? await fetchDeleteImpact(this.#getConfig, rootKey) : null;
    this._showcaseBusy = undefined;
    this._showcaseConfirm = homeKey;
  }

  async #showcaseAction(homeKey: string, install: boolean): Promise<void> {
    if (!this.#getConfig) return;
    this._showcaseBusy = homeKey;
    this._showcaseConfirm = undefined;
    try {
      const message = install
        ? await (async () => {
            const result = await installShowcase(this.#getConfig!, homeKey);
            if (!result.success) return result.error ?? "The Component Showcase could not be installed.";
            const added = `${result.pagesCreated} showcase page${result.pagesCreated === 1 ? "" : "s"} added under this website.`;
            return [added, ...(result.warnings ?? [])].join(" ");
          })()
        : await (async () => {
            const rootKey = this._showcase.get(homeKey)?.rootKey;
            const impact = this._showcaseImpact;
            if (rootKey && impact && !(await confirmDelete(this.#getConfig!, rootKey, impact.fingerprint))) {
              return "The links to the showcase changed while this was open, so nothing was removed. Choose Remove again to see them.";
            }
            const result = await removeShowcase(this.#getConfig!, homeKey);
            if (!result.success) return result.error ?? "The Component Showcase could not be removed.";
            const removed = `${result.pagesRemoved} showcase page${result.pagesRemoved === 1 ? "" : "s"} removed. Nothing of your own was deleted.`;
            return [removed, ...(result.warnings ?? [])].join(" ");
          })();
      const messages = new Map(this._showcaseMessage);
      messages.set(homeKey, message);
      this._showcaseMessage = messages;
      await this.#loadShowcase();
    } finally {
      this._showcaseBusy = undefined;
    }
  }

  #renderShowcase(site: GettingStartedWebsite) {
    const status = this._showcase.get(site.homeKey);
    if (!status) return nothing;
    const busy = this._showcaseBusy === site.homeKey;
    const message = this._showcaseMessage.get(site.homeKey);
    return html`
      <div class="showcase">
        <div class="showcase__body">
          <strong>Component Showcase</strong>
          <p class="muted">
            ${status.installed
              ? html`${status.pages} demonstration page${status.pages === 1 ? "" : "s"} in this website's own look${status.missingPages >
                0
                  ? html`. <strong>${status.missingPages}</strong> page${status.missingPages === 1 ? " has" : "s have"} been added to
                      the package since: install again to add ${status.missingPages === 1 ? "it" : "them"}. Your edits are kept.`
                  : ". Hidden from search engines and left out of the sitemap."}`
              : "One page per component, showing every built-in design, plus the design system. Hidden from search engines, left out of the sitemap, and removable in one click."}
          </p>
          ${message ? html`<p class="hint" role="status">${message}</p>` : nothing}
        </div>
        <div class="showcase__actions">
          <uui-button look="secondary" label="Install Component Showcase" ?disabled=${busy}
            .state=${busy ? "waiting" : undefined} @click=${() => void this.#showcaseAction(site.homeKey, true)}>
            ${status.installed ? "Install missing pages" : "Install Component Showcase"}
          </uui-button>
          ${status.installed && this._showcaseConfirm !== site.homeKey
            ? html`<uui-button look="secondary" color="danger" label="Remove Component Showcase" ?disabled=${busy}
                @click=${() => void this.#askRemoval(site.homeKey)}>Remove</uui-button>`
            : nothing}
        </div>
      </div>
      ${status.installed && this._showcaseConfirm === site.homeKey
        ? html`
            <div class="showcase showcase--confirm" role="alertdialog" aria-label="Remove the Component Showcase">
              <div class="showcase__body">
                <strong>Remove ${status.pages} demonstration page${status.pages === 1 ? "" : "s"}?</strong>
                <p class="muted">
                  The pages and images this package created are deleted. Pages of your own are never deleted: a
                  demonstration page you have built under is kept, and so is any demonstration image still used
                  elsewhere on the website. This cannot be undone, but the showcase can be installed again.
                </p>
                ${this._showcaseImpact
                  ? html`<p class="muted">
                      ${this._showcaseImpact.blocked
                        ? html`<strong>Content Guard does not allow this page to be deleted.</strong>`
                        : html`<strong>Content Guard:</strong> ${this._showcaseImpact.links}
                            link${this._showcaseImpact.links === 1 ? " points" : "s point"} to the showcase's index page, its
                            own pages included. Links on pages that stay will stop working.`}
                    </p>`
                  : nothing}
              </div>
              <div class="showcase__actions">
                <uui-button look="primary" color="danger" label="Yes, remove the showcase"
                  ?disabled=${busy || this._showcaseImpact?.blocked === true}
                  .state=${busy ? "waiting" : undefined}
                  @click=${() => void this.#showcaseAction(site.homeKey, false)}>Remove the showcase</uui-button>
                <uui-button look="secondary" label="Keep the showcase"
                  @click=${() => (this._showcaseConfirm = undefined)}>Keep it</uui-button>
              </div>
            </div>
          `
        : nothing}
    `;
  }

  #toggleHelp(id: string): void {
    const next = new Set(this._openHelp);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this._openHelp = next;
  }

  override render() {
    return html`
      <div class="layout">
        <header class="intro">
          <div>
            <h1>Getting Started</h1>
            <p>The steps to a finished website, checked against what each website already has.</p>
          </div>
          <uui-button look="outline" label="Check again" ?disabled=${this._loading} .state=${this._loading ? "waiting" : undefined}
            @click=${() => void this.#load()}>Check again</uui-button>
        </header>
        ${this.#renderChecklists()}
        ${this.#renderHelp()}
      </div>
    `;
  }

  #renderChecklists() {
    if (this._loadError) {
      return html`<uui-box><p class="error" role="alert">The setup status could not be loaded. Reload the page and try again.</p></uui-box>`;
    }

    const status = this._status;
    if (!status) return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;

    if (status.websites.length === 0) {
      const create = status.createWebsite;
      return html`
        <uui-box headline="Your first website">
          <p>There is no website yet${status.canCreateSites ? "" : " that you can open"}.</p>
          ${create ? html`<ol class="steps">${this.#renderStep(create, true)}</ol>` : nothing}
        </uui-box>
      `;
    }

    return html`${status.websites.map((site) => this.#renderWebsite(site))}`;
  }

  #renderWebsite(site: GettingStartedWebsite) {
    const next = nextStep(site);
    const percent = progressPercent(site);
    const label = progressLabel(site);
    return html`
      <uui-box headline=${site.name}>
        <div slot="header-actions">
          ${site.isComplete
            ? html`<uui-tag color="positive" look="primary">Ready</uui-tag>`
            : html`<uui-tag color="default" look="secondary">${label}</uui-tag>`}
        </div>
        <div class="progress" role="progressbar" aria-label=${`${site.name}: ${label}`} aria-valuemin="0" aria-valuemax="100"
          aria-valuenow=${percent}>
          <span style=${`width:${percent}%`}></span>
        </div>
        <ol class="steps">${site.steps.map((step) => this.#renderStep(step, step === next))}</ol>
        ${this.#renderShowcase(site)}
      </uui-box>
    `;
  }

  #renderStep(step: GettingStartedStep, isNext: boolean) {
    const href = stepHref(step);
    const state = step.done ? "done" : isNext ? "next" : "todo";
    return html`
      <li class="step step--${state}">
        <uui-icon name=${step.done ? "icon-check" : "icon-circle-dotted"} aria-hidden="true"></uui-icon>
        <div class="step__body">
          <div class="step__title">
            <strong>${step.title}</strong>
            ${step.optional ? html`<uui-tag look="secondary">Optional</uui-tag>` : nothing}
            <span class="visually-hidden">${step.done ? "Done" : "Not done"}</span>
          </div>
          <p class="muted">${step.description}</p>
          ${!step.done && step.hint ? html`<p class="hint">${step.hint}</p>` : nothing}
        </div>
        ${href
          ? html`<uui-button look=${isNext && !step.done ? "primary" : "secondary"} label=${step.actionLabel}
              href=${new URL(href, document.baseURI).toString()}>${step.actionLabel}</uui-button>`
          : nothing}
      </li>
    `;
  }

  #renderHelp() {
    return html`
      <uui-box headline="Help">
        <p class="muted">Short answers to the questions editors ask first.</p>
        <div class="help">
          ${HELP_TOPICS.map((topic) => {
            const open = this._openHelp.has(topic.id);
            return html`
              <section class="help__topic">
                <h3>
                  <button type="button" class="help__toggle" aria-expanded=${open ? "true" : "false"}
                    aria-controls=${`help-${topic.id}`} @click=${() => this.#toggleHelp(topic.id)}>
                    <uui-icon name=${open ? "icon-navigation-down" : "icon-navigation-right"} aria-hidden="true"></uui-icon>
                    ${topic.title}
                  </button>
                </h3>
                <div id=${`help-${topic.id}`} ?hidden=${!open}>
                  <p>${topic.summary}</p>
                  <ul>${topic.points.map((p) => html`<li>${p}</li>`)}</ul>
                </div>
              </section>
            `;
          })}
        </div>
      </uui-box>
    `;
  }

  static override styles = [
    css`
      :host {
        display: block;
      }
      .showcase {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-4);
        align-items: flex-start;
        justify-content: space-between;
        margin-top: var(--uui-size-space-4);
        padding-top: var(--uui-size-space-4);
        border-top: 1px solid var(--uui-color-divider-standalone);
      }
      .showcase__body {
        flex: 1 1 24rem;
      }
      .showcase__body p {
        margin: var(--uui-size-space-2) 0 0;
      }
      .showcase__actions {
        display: flex;
        gap: var(--uui-size-space-2);
        flex-wrap: wrap;
      }
      .showcase--confirm {
        border-top: none;
        padding: var(--uui-size-space-4);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-danger-standalone, #d42054);
        background: color-mix(in srgb, var(--uui-color-danger-standalone, #d42054) 8%, transparent);
        border: 1px solid var(--uui-color-danger-standalone, #d42054);
      }
      .layout {
        display: grid;
        gap: var(--uui-size-space-5);
        box-sizing: border-box;
        max-width: 80rem;
        margin-inline: auto;
        padding: var(--uui-size-space-6);
      }
      .intro { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: var(--uui-size-space-4); }
      .intro h1 { margin: 0; font-size: var(--uui-type-h3-size); line-height: 1.3; }
      .intro p { margin: var(--uui-size-space-1) 0 0; max-width: 48rem; color: var(--uui-color-text-alt); }
      .progress {
        height: 6px;
        border-radius: 3px;
        background: var(--uui-color-surface-alt);
        overflow: hidden;
        margin-bottom: var(--uui-size-space-4);
      }
      .progress span {
        display: block;
        height: 100%;
        background: var(--uui-color-positive);
      }
      .steps {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-3);
      }
      .step {
        display: grid;
        grid-template-columns: auto 1fr auto;
        gap: var(--uui-size-space-4);
        align-items: start;
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
      }
      .step--next {
        border-color: var(--uui-color-interactive-emphasis);
        box-shadow: 0 0 0 1px var(--uui-color-interactive-emphasis);
      }
      .step--done uui-icon {
        color: var(--uui-color-positive);
      }
      .step__title {
        display: flex;
        gap: var(--uui-size-space-2);
        align-items: center;
        flex-wrap: wrap;
      }
      .step__body p {
        margin: var(--uui-size-space-1) 0 0;
      }
      .muted {
        color: var(--uui-color-text-alt);
      }
      .hint {
        color: var(--uui-color-warning-standalone);
      }
      .error {
        color: var(--uui-color-danger-standalone);
      }
      .help {
        display: grid;
        gap: var(--uui-size-space-2);
      }
      .help__topic h3 {
        margin: 0;
        font-size: inherit;
      }
      .help__toggle {
        display: flex;
        gap: var(--uui-size-space-2);
        align-items: center;
        width: 100%;
        padding: var(--uui-size-space-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: inherit;
        font: inherit;
        font-weight: 600;
        text-align: start;
        cursor: pointer;
      }
      .help__toggle:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 2px;
      }
      .help__topic [id] {
        padding: 0 var(--uui-size-space-4) var(--uui-size-space-2);
      }
      .visually-hidden {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip: rect(0 0 0 0);
        white-space: nowrap;
      }
      @media (max-width: 640px) {
        .step {
          grid-template-columns: auto 1fr;
        }
        .step uui-button {
          grid-column: 2;
          justify-self: start;
        }
      }
    `,
  ];
}

export default UmbfyGettingStartedElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-getting-started": UmbfyGettingStartedElement;
  }
}
