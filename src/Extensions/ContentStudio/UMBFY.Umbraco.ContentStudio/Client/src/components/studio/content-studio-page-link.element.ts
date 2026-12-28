import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "@umbraco-cms/backoffice/document";
import type { PageLinkSlot } from "../../api/content-studio-page-content.api.js";
import { slotName, type LinkChoice } from "./page-content.helpers.js";

/** Lets the reviewer fill one link: with a suggested page, any page of the site, or a web address. */
@customElement("umbfy-content-studio-page-link")
export class ContentStudioPageLinkElement extends UmbLitElement {
  @property({ attribute: false })
  slotInfo?: PageLinkSlot;

  @property({ attribute: false })
  choice?: LinkChoice;

  @property({ type: Boolean })
  disabled = false;

  #change(change: Partial<LinkChoice>) {
    const choice: LinkChoice = {
      documentKey: "",
      url: "",
      text: this.choice?.text ?? this.slotInfo?.text ?? "",
      ...change,
    };
    const empty = !choice.documentKey && !choice.url;
    this.dispatchEvent(new CustomEvent<LinkChoice | undefined>("umbfy-link-change", { detail: empty ? undefined : choice }));
  }

  #pick(event: Event) {
    const documentKey = String((event.target as HTMLElement & { value?: string }).value ?? "").split(",")[0];
    if (documentKey !== (this.choice?.documentKey ?? "")) this.#change({ documentKey });
  }

  #renderSuggestions(slot: PageLinkSlot) {
    if (this.choice) return nothing;
    if (!slot.suggestions.length) return html`<p>${this.localize.term("contentStudio_pageLinkNoMatch")}</p>`;
    return html`<p>${this.localize.term("contentStudio_pageLinkSuggestions")}</p>
      <div class="suggestions">
        ${slot.suggestions.map(
          (s) => html`<uui-button
            look="outline"
            ?disabled=${this.disabled}
            label=${s.name}
            @click=${() => this.#change({ documentKey: s.documentKey })}
          ></uui-button>`,
        )}
      </div>`;
  }

  #renderUrl(choice?: LinkChoice) {
    const label = this.localize.term(choice?.url ? "contentStudio_pageLinkUrl" : "contentStudio_pageLinkOrUrl");
    return html`<label>
      ${label}
      <uui-input
        label=${label}
        placeholder="https://"
        maxlength="2000"
        ?disabled=${this.disabled}
        .value=${choice?.url ?? ""}
        @input=${(e: Event) => this.#change({ url: String((e.target as HTMLInputElement).value).trim() })}
      ></uui-input>
    </label>`;
  }

  #renderText(choice: LinkChoice) {
    const label = this.localize.term("contentStudio_pageLinkText");
    return html`<label>
      ${label}
      <uui-input
        label=${label}
        maxlength="200"
        ?disabled=${this.disabled}
        .value=${choice.text}
        @input=${(e: Event) => this.#change({ ...choice, text: String((e.target as HTMLInputElement).value) })}
      ></uui-input>
      <small class="muted">${this.localize.term("contentStudio_pageLinkTextHint")}</small>
    </label>`;
  }

  override render() {
    const slot = this.slotInfo;
    if (!slot) return nothing;
    const choice = this.choice;
    const takesUrl = slot.kind === "link";
    return html`<fieldset data-testid=${`cs-page-link-${slot.sectionId}-${slot.slot}`}>
      <legend>
        ${slotName(slot)}
        ${slot.mandatory
          ? html`<uui-tag look="secondary">${this.localize.term("contentStudio_pageContentRequired")}</uui-tag>`
          : nothing}
      </legend>
      ${takesUrl && slot.text && !choice
        ? html`<p class="muted">${this.localize.term("contentStudio_pageLinkIdea")}: ${slot.text}</p>`
        : nothing}
      ${this.#renderSuggestions(slot)}
      ${choice?.url
        ? nothing
        : html`<umb-input-document
            max="1"
            ?readonly=${this.disabled}
            .value=${choice?.documentKey ?? ""}
            @change=${(e: Event) => this.#pick(e)}
          ></umb-input-document>`}
      ${takesUrl && !choice?.documentKey ? this.#renderUrl(choice) : nothing}
      ${takesUrl && choice ? this.#renderText(choice) : nothing}
    </fieldset>`;
  }

  static override styles = [
    UmbTextStyles,
    css`
      fieldset {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        margin-top: var(--uui-size-space-4);
      }
      legend {
        font-weight: 700;
      }
      .muted {
        color: var(--uui-color-text-alt);
      }
      .suggestions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        margin-bottom: var(--uui-size-space-4);
      }
      label {
        display: grid;
        gap: var(--uui-size-space-1);
        margin-top: var(--uui-size-space-3);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-page-link": ContentStudioPageLinkElement;
  }
}
