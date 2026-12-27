import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  createStarterSite,
  deleteSubmission,
  downloadSubmissionsCsv,
  fetchStarterSitePreview,
  fetchStarterSites,
  fetchSubmissions,
  type FormSubmission,
  type StarterSiteCatalog,
  type StarterSiteImportResponse,
  type StarterSiteSummary,
} from "../api/starter-sites.api.js";
import "./clone-site.element.js";
import "./schema-status.element.js";
import "./licence.element.js";

type Tab = "create" | "clone" | "submissions" | "licence" | "installation";

const DELIVERY_LABELS: Record<string, { label: string; color: "positive" | "warning" | "danger" | "default" }> = {
  sent: { label: "Emailed", color: "positive" },
  "email-not-configured": { label: "Saved — email not configured", color: "warning" },
  "no-recipient": { label: "Saved — no recipient set", color: "warning" },
  "email-failed": { label: "Saved — email failed", color: "danger" },
  pending: { label: "Saved", color: "default" },
};

/**
 * "Starter Sites" dashboard (Content section): create a complete website from a kit in four
 * steps, and read the enquiries sent through contact forms.
 */
@customElement("umbfy-starter-sites-dashboard")
export class UmbfyStarterSitesDashboardElement extends UmbLitElement {
  @state() private _tab: Tab = "create";
  @state() private _catalog?: StarterSiteCatalog;
  @state() private _loadError = false;
  @state() private _kitId = "";
  @state() private _themeId = "";
  @state() private _siteName = "";
  @state() private _hostname = "";
  @state() private _createEditorGroup = false;

  /** Phase 2: on by default — a demonstration site is more useful with the showcase than without it. */
  @state() private _includeShowcase = true;
  @state() private _previews: Record<string, string> = {};
  @state() private _busy = false;
  @state() private _result?: StarterSiteImportResponse;
  @state() private _submissions: FormSubmission[] = [];
  @state() private _submissionTotal = 0;
  @state() private _submissionsLoaded = false;
  @state() private _expanded = new Set<string>();

  #getConfig?: StarterKitAuthConfigProvider;
  #previewAbort?: AbortController;

  override async connectedCallback(): Promise<void> {
    super.connectedCallback();
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("No auth context");
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      this._catalog = await fetchStarterSites(this.#getConfig);
      const first = this._catalog.kits.find((k) => k.id !== "blank" && !k.locked) ?? this._catalog.kits[0];
      if (first) this.#selectKit(first);
    } catch {
      this._loadError = true;
    }
  }

  get #kit(): StarterSiteSummary | undefined {
    return this._catalog?.kits.find((k) => k.id === this._kitId);
  }

  #selectKit(kit: StarterSiteSummary): void {
    const previousDefault = this.#kit?.defaultSiteName;
    this._kitId = kit.id;
    const recommended = this._catalog?.themes.find((t) => t.id === kit.defaultThemeId);
    this._themeId = recommended?.locked ? (this._catalog?.themes.find((t) => !t.locked)?.id ?? kit.defaultThemeId) : kit.defaultThemeId;
    if (!this._siteName || this._siteName === previousDefault) this._siteName = kit.defaultSiteName;
    this._result = undefined;
    void this.#loadPreviews();
  }

  #selectTheme(themeId: string): void {
    this._themeId = themeId;
    void this.#loadPreviews();
  }

  async #loadPreviews(): Promise<void> {
    if (!this.#getConfig || !this._catalog) return;
    this.#previewAbort?.abort();
    this.#previewAbort = new AbortController();
    const signal = this.#previewAbort.signal;
    const theme = this._themeId;
    // Selected kit in the chosen theme; the other cards in their own default theme.
    const wanted = this._catalog.kits.map((k) => ({ kit: k.id, theme: k.id === this._kitId ? theme : k.defaultThemeId }));
    await Promise.all(
      wanted.map(async ({ kit, theme: t }) => {
        const key = `${kit}|${t}`;
        if (this._previews[key]) return;
        try {
          const url = await fetchStarterSitePreview(this.#getConfig!, kit, t, signal);
          this._previews = { ...this._previews, [key]: url };
        } catch {
          // Preview is decorative; the card still works without it.
        }
      }),
    );
  }

  #preview(kit: StarterSiteSummary): string | undefined {
    const theme = kit.id === this._kitId ? this._themeId : kit.defaultThemeId;
    return this._previews[`${kit.id}|${theme}`];
  }

  async #create(): Promise<void> {
    if (!this.#getConfig || !this._kitId || !this._siteName.trim()) return;
    this._busy = true;
    this._result = undefined;
    this._result = await createStarterSite(this.#getConfig, {
      kitId: this._kitId,
      themeId: this._themeId,
      siteName: this._siteName.trim(),
      hostname: this._hostname.trim() || undefined,
      createEditorGroup: this._createEditorGroup,
      includeComponentShowcase: this._includeShowcase,
    });
    this._busy = false;
  }

  #open(key: string): void {
    // Full navigation so the content tree shows the new site straight away.
    window.location.assign(new URL(`section/content/workspace/document/edit/${key}`, document.baseURI).toString());
  }

  async #loadSubmissions(more = false): Promise<void> {
    if (!this.#getConfig) return;
    const skip = more ? this._submissions.length : 0;
    try {
      const list = await fetchSubmissions(this.#getConfig, skip, 50);
      this._submissions = more ? [...this._submissions, ...list.items] : list.items;
      this._submissionTotal = list.total;
    } catch {
      this._submissions = [];
      this._submissionTotal = 0;
    }
    this._submissionsLoaded = true;
  }

  async #delete(item: FormSubmission): Promise<void> {
    if (!this.#getConfig || !confirm(`Delete the message from ${item.name}? This cannot be undone.`)) return;
    await deleteSubmission(this.#getConfig, item.key);
    this._submissions = this._submissions.filter((s) => s.key !== item.key);
    this._submissionTotal = Math.max(0, this._submissionTotal - 1);
  }

  #switchTab(tab: Tab): void {
    this._tab = tab;
    if (tab === "submissions" && !this._submissionsLoaded) void this.#loadSubmissions();
  }

  override render() {
    return html`
      <header class="intro">
        <div>
          <h1>Starter Sites</h1>
          <p>Create a complete website in one click: pages, header, footer, images and a working contact form. You can change everything afterwards.</p>
        </div>
      </header>
      <uui-tab-group>
          <uui-tab label="Create a website" ?active=${this._tab === "create"} @click=${() => this.#switchTab("create")}>Create a website</uui-tab>
          <uui-tab label="Clone a website" ?active=${this._tab === "clone"} @click=${() => this.#switchTab("clone")}>Clone a website</uui-tab>
          <uui-tab label="Form submissions" ?active=${this._tab === "submissions"} @click=${() => this.#switchTab("submissions")}>Form submissions</uui-tab>
          ${this._catalog?.canCreate
            ? html`<uui-tab label="Licence" ?active=${this._tab === "licence"} @click=${() => this.#switchTab("licence")}>Licence</uui-tab>`
            : nothing}
          ${this._catalog?.canCreate
            ? html`<uui-tab label="Installation" ?active=${this._tab === "installation"} @click=${() => this.#switchTab("installation")}>Installation</uui-tab>`
            : nothing}
        </uui-tab-group>
      ${this._tab === "create"
        ? this.#renderCreate()
        : this._tab === "clone"
          ? html`<umbfy-sk-clone-site .getConfig=${this.#getConfig} ?canCreate=${this._catalog?.canCreate ?? false}></umbfy-sk-clone-site>`
          : this._tab === "licence"
            ? html`<umbfy-sk-licence .getConfig=${this.#getConfig} ?canCreate=${this._catalog?.canCreate ?? false}></umbfy-sk-licence>`
          : this._tab === "installation"
            ? html`<umbfy-sk-schema-status .getConfig=${this.#getConfig} ?canCreate=${this._catalog?.canCreate ?? false}></umbfy-sk-schema-status>`
            : this.#renderSubmissions()}
    `;
  }

  #renderCreate() {
    if (this._loadError) {
      return html`<uui-box><p class="error">The starter sites could not be loaded. Reload the page, or check that the UMBFY Starter Kit is installed.</p></uui-box>`;
    }
    if (!this._catalog) {
      return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;
    }
    const kit = this.#kit;
    const theme = this._catalog.themes.find((t) => t.id === this._themeId);
    return html`
      <uui-box headline="1. Choose a starting point">
        <div class="kits" role="radiogroup" aria-label="Starter sites">
          ${this._catalog.kits.map(
            (k) => html`
              <button
                type="button"
                class="kit ${k.id === this._kitId ? "selected" : ""}"
                role="radio"
                aria-checked=${k.id === this._kitId}
                @click=${() => this.#selectKit(k)}>
                <div class="kit__preview">
                  ${this.#preview(k) ? html`<img src=${this.#preview(k)!} alt="" />` : html`<uui-loader></uui-loader>`}
                </div>
                <div class="kit__body">
                  <strong>${k.name}</strong>
                  <span class="muted">${k.tagline}</span>
                  <span class="meta">${k.pageCount} pages · ${k.category}</span>
                  ${k.locked ? html`<uui-tag color="warning" look="secondary">Not in your plan</uui-tag>` : nothing}
                </div>
              </button>
            `,
          )}
        </div>
        ${kit
          ? html`<div class="kit-detail">
              <p>${kit.description}</p>
              <div class="chips">${kit.features.map((f) => html`<uui-tag look="secondary">${f}</uui-tag>`)}</div>
              <details>
                <summary>Pages included (${kit.pageCount})</summary>
                <p class="muted">${kit.pages.join(" · ")}</p>
              </details>
            </div>`
          : nothing}
      </uui-box>

      <uui-box headline="2. Choose a theme">
        <div class="themes" role="radiogroup" aria-label="Themes">
          ${this._catalog.themes.map(
            (t) => html`
              <button
                type="button"
                class="theme ${t.id === this._themeId ? "selected" : ""}"
                role="radio"
                aria-checked=${t.id === this._themeId}
                ?disabled=${t.locked}
                title=${t.description}
                @click=${() => this.#selectTheme(t.id)}>
                <span class="swatch" style="background:${t.surface}">
                  <span style="background:${t.primary}"></span>
                  <span style="background:${t.accent}"></span>
                  <span style="background:${t.inverse}"></span>
                </span>
                <span>${t.name}${kit && t.id === kit.defaultThemeId ? html` <em class="muted">(recommended)</em>` : nothing}${t.locked
                  ? html` <em class="muted">(not in your plan)</em>`
                  : nothing}</span>
              </button>
            `,
          )}
        </div>
        ${theme ? html`<p class="muted">${theme.description} Fine-tune it at any time in Content › Global Configuration › your site › Designs, or choose another theme on your site's Settings › Design tab.</p>` : nothing}
      </uui-box>

      <uui-box headline="3. Name your website">
        <div class="fields">
          <uui-form-layout-item>
            <uui-label slot="label" for="site-name" required>Site name</uui-label>
            <span slot="description">Shown in the header, browser tab and footer. Used as the name of the site in the content tree.</span>
            <uui-input
              id="site-name"
              .value=${this._siteName}
              maxlength="100"
              required
              @input=${(e: Event) => (this._siteName = (e.target as HTMLInputElement).value)}></uui-input>
          </uui-form-layout-item>
          <uui-form-layout-item>
            <uui-label slot="label" for="host-name">Domain (optional)</uui-label>
            <span slot="description">e.g. www.example.com. Leave empty while you build the site and add it later under Culture and Hostnames. Until then, browsing an address no website claims (such as localhost) shows the first website in the content tree.</span>
            <uui-input
              id="host-name"
              .value=${this._hostname}
              placeholder="www.example.com"
              @input=${(e: Event) => (this._hostname = (e.target as HTMLInputElement).value)}></uui-input>
          </uui-form-layout-item>
          <uui-checkbox .checked=${this._createEditorGroup} label="Create an editor group for this website"
            @change=${(e: Event) => (this._createEditorGroup = (e.target as HTMLInputElement).checked)}>
            Create an editor group for this website (<em>${this._siteName.trim() || "…"} Editors</em>): they can edit and publish its
            pages and images only. Its settings and design stay with administrators.
          </uui-checkbox>
          <uui-checkbox .checked=${this._includeShowcase} label="Include the Component Showcase"
            @change=${(e: Event) => (this._includeShowcase = (e.target as HTMLInputElement).checked)}>
            Include the <strong>Component Showcase</strong>: one page per component showing every built-in design, plus the design
            system, all in this website's look. The pages are hidden from search engines and left out of the sitemap, and you can
            remove them in one click later.
          </uui-checkbox>
        </div>
      </uui-box>

      <uui-box headline="4. Create">
        ${this._catalog.canCreate
          ? html`
              ${kit?.locked || theme?.locked
                ? html`<div class="notice notice--error" role="status">
                    ${kit?.locked ? "This starter site" : "This look"} is not included in your plan. Choose another, or upgrade the plan
                    (Starter Sites › Licence).
                  </div>`
                : nothing}
              <p>
                This creates <strong>${kit?.pageCount ?? 0} pages</strong> and their images as a new website called
                <strong>${this._siteName || "…"}</strong> using the <strong>${theme?.name ?? ""}</strong> theme. Nothing existing is changed.
              </p>
              <uui-button
                look="primary"
                color="positive"
                label="Create website"
                .state=${this._busy ? "waiting" : this._result?.success ? "success" : this._result ? "failed" : undefined}
                ?disabled=${this._busy || !this._siteName.trim() || !kit || kit.locked || !!theme?.locked}
                @click=${this.#create}>Create website</uui-button>
            `
          : html`<p class="muted">Only administrators can create websites. Ask an administrator to create one for you.</p>`}
        ${this.#renderResult()}
      </uui-box>
    `;
  }

  #renderResult() {
    const r = this._result;
    if (!r) return nothing;
    if (!r.success) {
      return html`<div class="notice notice--error" role="alert">${r.error ?? "The website could not be created."}</div>`;
    }
    return html`
      <div class="notice notice--success" role="status">
        <strong>Your website is ready.</strong> ${r.pagesCreated} pages and ${r.mediaCreated} images were created and published.
        ${r.editorGroup ? html`The user group <strong>${r.editorGroup}</strong> was created; add users to it under Users.` : nothing}
        ${r.showcaseInstalled ? html`The <strong>Component Showcase</strong> was added under the home page.` : nothing}
        <div class="actions">
          <uui-button look="primary" label="Open in Content" @click=${() => this.#open(r.homeKey!)}>Open in Content</uui-button>
        </div>
        <p class="muted">Next steps: replace the images and texts, then open Content › Global Configuration › your site to set the logo and contact details (Company tab) and the Form Notification Email (Website tab, so contact form messages reach you). Menus, headers and footers are in its Navigation folder; themes in Designs.</p>
        ${r.warnings.length
          ? html`<details><summary>${r.warnings.length} note(s)</summary><ul>${r.warnings.map((w) => html`<li>${w}</li>`)}</ul></details>`
          : nothing}
      </div>
    `;
  }

  #renderSubmissions() {
    if (!this._submissionsLoaded) return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;
    return html`
      <uui-box headline="Form submissions (${this._submissionTotal})">
        <div slot="header-actions">
          <uui-button look="secondary" label="Refresh" @click=${() => this.#loadSubmissions()}>Refresh</uui-button>
          <uui-button look="secondary" label="Export CSV" ?disabled=${!this._submissionTotal} @click=${() => this.#getConfig && downloadSubmissionsCsv(this.#getConfig)}>Export CSV</uui-button>
        </div>
        ${this._submissions.length === 0
          ? html`<p class="muted">No messages yet. Messages sent through any Contact Form block appear here — even when email sending is not configured.</p>`
          : html`
              <uui-table aria-label="Form submissions">
                <uui-table-head>
                  <uui-table-head-cell>Received</uui-table-head-cell>
                  <uui-table-head-cell>From</uui-table-head-cell>
                  <uui-table-head-cell>Message</uui-table-head-cell>
                  <uui-table-head-cell>Status</uui-table-head-cell>
                  <uui-table-head-cell></uui-table-head-cell>
                </uui-table-head>
                ${this._submissions.map((s) => this.#renderRow(s))}
              </uui-table>
              ${this._submissions.length < this._submissionTotal
                ? html`<uui-button look="secondary" label="Load more" @click=${() => this.#loadSubmissions(true)}>Load more</uui-button>`
                : nothing}
            `}
      </uui-box>
    `;
  }

  #renderRow(s: FormSubmission) {
    const expanded = this._expanded.has(s.key);
    const delivery = DELIVERY_LABELS[s.deliveryStatus] ?? DELIVERY_LABELS.pending;
    const toggle = () => {
      const next = new Set(this._expanded);
      if (expanded) next.delete(s.key);
      else next.add(s.key);
      this._expanded = next;
    };
    return html`
      <uui-table-row>
        <uui-table-cell>${new Date(s.createdUtc).toLocaleString()}<br /><span class="muted">${s.formName}</span></uui-table-cell>
        <uui-table-cell>
          <strong>${s.name}</strong><br />
          <a href="mailto:${s.email}">${s.email}</a>
          ${s.phone ? html`<br /><span class="muted">${s.phone}</span>` : nothing}
          ${s.company ? html`<br /><span class="muted">${s.company}</span>` : nothing}
        </uui-table-cell>
        <uui-table-cell class="message">
          ${s.subject ? html`<strong>${s.subject}</strong><br />` : nothing}
          <span class=${expanded ? "full" : "clamp"}>${s.message}</span>
          ${s.message.length > 140 ? html`<button type="button" class="link" @click=${toggle}>${expanded ? "Show less" : "Show more"}</button>` : nothing}
        </uui-table-cell>
        <uui-table-cell><uui-tag color=${delivery.color} look="secondary">${delivery.label}</uui-tag></uui-table-cell>
        <uui-table-cell>
          <uui-button compact look="secondary" color="danger" label="Delete message from ${s.name}" @click=${() => this.#delete(s)}>
            <uui-icon name="icon-trash"></uui-icon>
          </uui-button>
        </uui-table-cell>
      </uui-table-row>
    `;
  }

  static override styles = css`
    :host { display: grid; gap: var(--uui-size-space-5); box-sizing: border-box; max-width: 80rem; margin-inline: auto; padding: var(--uui-size-space-6); }
    h2 { margin: 0 0 var(--uui-size-space-2); }
    .intro { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: var(--uui-size-space-4); }
    .intro h1 { margin: 0; font-size: var(--uui-type-h3-size); line-height: 1.3; }
    .intro p { margin: var(--uui-size-space-1) 0 0; max-width: 48rem; color: var(--uui-color-text-alt); }
    .muted { color: var(--uui-color-text-alt); }
    .meta { font-size: var(--uui-type-small-size); color: var(--uui-color-text-alt); }
    .error { color: var(--uui-color-danger); }
    .kits { display: grid; gap: var(--uui-size-space-5); grid-template-columns: repeat(auto-fill, minmax(15rem, 1fr)); }
    .kit, .theme {
      font: inherit; color: inherit; text-align: start; cursor: pointer; background: var(--uui-color-surface);
      border: 2px solid var(--uui-color-border); border-radius: var(--uui-border-radius-3, 6px); padding: 0; overflow: hidden;
    }
    .kit:hover, .theme:hover { border-color: var(--uui-color-border-emphasis); }
    .kit:focus-visible, .theme:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .kit.selected, .theme.selected { border-color: var(--uui-color-selected); box-shadow: 0 0 0 2px var(--uui-color-selected); }
    .kit__preview { aspect-ratio: 640 / 420; background: var(--uui-color-surface-alt); display: grid; place-items: center; }
    .kit__preview img { width: 100%; height: 100%; display: block; object-fit: cover; }
    .kit__body { display: grid; gap: 2px; padding: var(--uui-size-space-4); }
    .kit-detail { margin-top: var(--uui-size-space-5); }
    .chips { display: flex; flex-wrap: wrap; gap: var(--uui-size-space-2); margin-bottom: var(--uui-size-space-3); }
    .themes { display: flex; flex-wrap: wrap; gap: var(--uui-size-space-4); margin-bottom: var(--uui-size-space-3); }
    .theme { display: flex; align-items: center; gap: var(--uui-size-space-3); padding: var(--uui-size-space-3) var(--uui-size-space-4); }
    .swatch { display: inline-flex; gap: 3px; padding: 5px; border-radius: 999px; border: 1px solid var(--uui-color-border); }
    .swatch span { width: 16px; height: 16px; border-radius: 50%; display: block; }
    .fields { display: grid; gap: var(--uui-size-space-4); max-width: 40rem; }
    .fields uui-input { width: 100%; }
    .notice { margin-top: var(--uui-size-space-5); padding: var(--uui-size-space-4) var(--uui-size-space-5); border-radius: var(--uui-border-radius-3, 6px); }
    .notice--success { background: var(--uui-color-positive-standalone, #e6f4ea); background: color-mix(in srgb, var(--uui-color-positive) 12%, transparent); border: 1px solid var(--uui-color-positive); }
    .notice--error { background: color-mix(in srgb, var(--uui-color-danger) 10%, transparent); border: 1px solid var(--uui-color-danger); }
    .actions { margin: var(--uui-size-space-4) 0; }
    .message { max-width: 32rem; white-space: pre-line; }
    .clamp { display: -webkit-box; -webkit-line-clamp: 3; -webkit-box-orient: vertical; overflow: hidden; }
    .link { background: none; border: 0; padding: 0; color: var(--uui-color-interactive); cursor: pointer; font: inherit; text-decoration: underline; }
    [slot="header-actions"] { display: flex; gap: var(--uui-size-space-3); }
  `;
}

export default UmbfyStarterSitesDashboardElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-starter-sites-dashboard": UmbfyStarterSitesDashboardElement;
  }
}
