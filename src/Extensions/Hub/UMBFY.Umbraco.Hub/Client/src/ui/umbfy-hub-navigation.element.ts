import { css, html, nothing, customElement, property, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { activeItem } from "../shell/navigation.js";
import "./umbfy-hub-section-brand.element.js";

export interface UmbfyNavigationLink {
  label: string;
  icon: string;
  href: string;
  heading?: string;
  childrenElement?: string;
}

export interface UmbfyNavigationGroup {
  id: string;
  /** Without a label the links stand on their own, above or below the groups. */
  label?: string;
  /** The group's own address, which opens its first link. */
  base: string;
  links: UmbfyNavigationLink[];
}

const FOLDED_KEY = "umbfy-navigation-folded";

function readFolded(): Set<string> {
  try {
    return new Set(JSON.parse(localStorage.getItem(FOLDED_KEY) ?? "[]") as string[]);
  } catch {
    return new Set();
  }
}

/** The side navigation of the UMBFY section: one group per package, like Settings. */
@customElement("umbfy-hub-navigation")
export class UmbfyHubNavigationElement extends UmbLitElement {
  @property({ attribute: false })
  groups: UmbfyNavigationGroup[] = [];

  @state() private _location = window.location.pathname;
  @state() private _folded = readFolded();

  #onNavigated = (): void => {
    this._location = window.location.pathname;
  };

  override connectedCallback(): void {
    super.connectedCallback();
    window.addEventListener("changestate", this.#onNavigated);
    this.#onNavigated();
  }

  override disconnectedCallback(): void {
    window.removeEventListener("changestate", this.#onNavigated);
    super.disconnectedCallback();
  }

  #toggle(id: string): void {
    const folded = new Set(this._folded);
    if (!folded.delete(id)) folded.add(id);
    this._folded = folded;
    try {
      localStorage.setItem(FOLDED_KEY, JSON.stringify([...folded]));
    } catch {
      // Private mode: the choice lasts until the page is reloaded.
    }
  }

  /** The groups are longer than most screens: a page opened by its address must not have its link out of sight. */
  override updated(): void {
    const active = this.renderRoot.querySelector("a.active");
    // Packages arrive one by one and move the link, so look again when there are more.
    const shown = `${active?.getAttribute("href")} ${this.groups.length}`;
    if (shown === this.#shown) return;
    this.#shown = shown;
    active?.scrollIntoView({ block: "nearest" });
  }

  #shown?: string;

  override render() {
    const active = activeItem(
      this._location,
      this.groups.map((g) => ({ base: g.base, hrefs: g.links.map((l) => l.href) })),
    );
    return html`
      <umbfy-hub-section-brand></umbfy-hub-section-brand>
      <nav aria-label="UMBFY" data-testid="umbfy-navigation">${repeat(
        this.groups,
        (group) => group.id,
        (group) => this.#renderGroup(group, active),
      )}</nav>
    `;
  }

  #renderGroup(group: UmbfyNavigationGroup, active?: string) {
    if (!group.label) return html`<div class="group">${this.#renderLinks(group.links, active)}</div>`;
    const label = this.localize.string(group.label);
    const open = !this._folded.has(group.id);
    const id = `group-${group.id.replace(/[^\w-]/g, "-")}`;
    return html`
      <section class="group" data-group=${group.id}>
        <h3>
          <button type="button" aria-expanded=${open ? "true" : "false"} aria-controls=${id} @click=${() => this.#toggle(group.id)}>
            <span>${label}</span>
            <uui-symbol-expand ?open=${open}></uui-symbol-expand>
          </button>
        </h3>
        <div id=${id} ?hidden=${!open}>${this.#renderLinks(group.links, active)}</div>
      </section>
    `;
  }

  #child?: { href: string; tag: string; element: HTMLElement };
  #renderChildren(link: UmbfyNavigationLink, current: boolean) {
    const tag = link.childrenElement;
    if (!current || !tag || !/^umbfy-[a-z0-9]+(?:-[a-z0-9]+)+$/.test(tag)) return nothing;
    let child = this.#child;
    if (!child || child.href !== link.href || child.tag !== tag) {
      const element = document.createElement(tag);
      element.setAttribute("base-path", link.href);
      this.#child = child = { href: link.href, tag, element };
    }
    return html`<div class="child-navigation">${child.element}</div>`;
  }

  #renderLinks(links: UmbfyNavigationLink[], active?: string) {
    // By address: an icon loads on its own time, so an element reused for another link can end up with the wrong one.
    return repeat(links, (link) => link.href, (link, index) => {
      const heading = link.heading && link.heading !== links[index - 1]?.heading ? link.heading : undefined;
      const current = link.href === active;
      return html`
        ${heading ? html`<p class="heading">${this.localize.string(heading)}</p>` : nothing}
        <a href=${link.href} class=${current ? "active" : ""} aria-current=${current ? "page" : "false"}>
          <umb-icon name=${link.icon}></umb-icon>
          <span>${this.localize.string(link.label)}</span>
        </a>
        ${this.#renderChildren(link, current)}
      `;
    });
  }

  static override styles = css`
    :host {
      display: block;
      padding-bottom: var(--uui-size-space-6);
    }
    umbfy-hub-section-brand {
      height: 60px;
    }
    .group + .group {
      margin-top: var(--uui-size-space-3);
      padding-top: var(--uui-size-space-3);
      border-top: 1px solid var(--uui-color-divider);
    }
    h3 {
      margin: 0;
      font-size: inherit;
    }
    button {
      all: unset;
      box-sizing: border-box;
      width: 100%;
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: var(--uui-size-space-2) var(--uui-size-space-5);
      font-weight: 700;
      color: var(--uui-color-text);
      cursor: pointer;
    }
    button:hover {
      color: var(--uui-color-interactive-emphasis);
    }
    .heading {
      margin: var(--uui-size-space-2) 0 0;
      padding: var(--uui-size-space-1) var(--uui-size-space-5);
      font-size: var(--uui-type-small-size);
      font-weight: 400;
      color: var(--uui-color-text-alt);
    }
    a {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      min-height: 36px;
      box-sizing: border-box;
      padding: var(--uui-size-space-1) var(--uui-size-space-5);
      color: var(--uui-color-interactive);
      font-weight: 500;
      text-decoration: none;
    }
    a:hover {
      background: var(--uui-color-surface-emphasis);
      color: var(--uui-color-interactive-emphasis);
    }
    a.active {
      background: var(--uui-color-current);
      color: var(--uui-color-current-contrast);
      font-weight: 700;
    }
    a:focus-visible,
    button:focus-visible {
      outline: 2px solid var(--uui-color-focus);
      outline-offset: -2px;
    }
    .child-navigation { padding: 0 var(--uui-size-space-3) var(--uui-size-space-2) var(--uui-size-space-5); }
    umb-icon {
      flex: none;
      font-size: 1.15rem;
    }
    [hidden] {
      display: none;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-navigation": UmbfyHubNavigationElement;
  }
}
