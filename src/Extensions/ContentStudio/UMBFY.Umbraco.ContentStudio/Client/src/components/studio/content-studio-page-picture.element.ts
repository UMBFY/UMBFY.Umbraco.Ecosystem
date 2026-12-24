import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "@umbraco-cms/backoffice/imaging";
import "@umbraco-cms/backoffice/media";
import type { PagePictureSlot, PagePictureSuggestion } from "../../api/content-studio-page-content.api.js";
import type { PictureChoice } from "./page-content.helpers.js";

/** Lets the reviewer fill one picture place: from matching pictures, or with Umbraco's own media picker. */
@customElement("umbfy-content-studio-page-picture")
export class ContentStudioPagePictureElement extends UmbLitElement {
  @property({ attribute: false })
  slotInfo?: PagePictureSlot;

  @property({ attribute: false })
  choice?: PictureChoice;

  @property({ type: Boolean })
  disabled = false;

  #change(choice?: PictureChoice) {
    this.dispatchEvent(new CustomEvent<PictureChoice | undefined>("umbfy-picture-change", { detail: choice }));
  }

  #pick(event: Event) {
    const mediaKey = String((event.target as HTMLElement & { value?: string }).value ?? "").split(",")[0];
    if (mediaKey === (this.choice?.mediaKey ?? "")) return;
    this.#change(mediaKey ? { mediaKey, altText: "" } : undefined);
  }

  #renderSuggestion(suggestion: PagePictureSuggestion) {
    return html`<button
      type="button"
      ?disabled=${this.disabled}
      title=${suggestion.name}
      @click=${() => this.#change({ mediaKey: suggestion.mediaKey, altText: suggestion.altText })}
    >
      <umb-imaging-thumbnail
        .unique=${suggestion.mediaKey}
        .width=${200}
        .height=${140}
        .alt=${suggestion.altText || suggestion.name}
      ></umb-imaging-thumbnail>
      <span>${suggestion.name}</span>
    </button>`;
  }

  #renderAltText(slot: PagePictureSlot, choice: PictureChoice) {
    if (!slot.takesAltText)
      return html`<p class="muted">${this.localize.term("contentStudio_pagePictureNoAltField")}</p>`;
    const label = this.localize.term("contentStudio_pagePictureAlt");
    return html`<label>
      ${label}
      <uui-input
        label=${label}
        maxlength=${slot.maxAltTextLength}
        ?disabled=${this.disabled}
        .value=${choice.altText}
        @input=${(e: Event) => this.#change({ ...choice, altText: String((e.target as HTMLInputElement).value) })}
      ></uui-input>
      <small class="muted">${this.localize.term("contentStudio_pagePictureAltHint")}</small>
    </label>`;
  }

  override render() {
    const slot = this.slotInfo;
    if (!slot) return nothing;
    const choice = this.choice;
    return html`<fieldset data-testid=${`cs-page-picture-${slot.sectionId}-${slot.slot}`}>
      <legend>
        ${slot.name}
        ${slot.mandatory
          ? html`<uui-tag look="secondary">${this.localize.term("contentStudio_pageContentRequired")}</uui-tag>`
          : nothing}
      </legend>
      <p class="muted">
        ${slot.idea ? html`${this.localize.term("contentStudio_pagePictureIdea")}: ${slot.idea}` : nothing}
        ${slot.size ? html` (${slot.size.width} × ${slot.size.height} px)` : nothing}
      </p>
      ${choice
        ? nothing
        : slot.suggestions.length
          ? html`<p>${this.localize.term("contentStudio_pagePictureSuggestions")}</p>
              <div class="suggestions">${slot.suggestions.map((s) => this.#renderSuggestion(s))}</div>`
          : html`<p>${this.localize.term("contentStudio_pagePictureNoMatch")}</p>`}
      <umb-input-media
        max="1"
        ?readonly=${this.disabled}
        .value=${choice?.mediaKey ?? ""}
        @change=${(e: Event) => this.#pick(e)}
      ></umb-input-media>
      ${choice ? this.#renderAltText(slot, choice) : nothing}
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
        display: grid;
        gap: var(--uui-size-space-3);
        grid-template-columns: repeat(auto-fill, minmax(130px, 1fr));
        margin-bottom: var(--uui-size-space-4);
      }
      .suggestions button {
        background: none;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        color: inherit;
        cursor: pointer;
        font: inherit;
        overflow: hidden;
        padding: 0;
      }
      .suggestions button:hover:not(:disabled) {
        border-color: var(--uui-color-interactive-emphasis);
      }
      .suggestions button:focus-visible {
        outline: 2px solid var(--uui-color-focus);
      }
      .suggestions umb-imaging-thumbnail {
        display: block;
        height: 90px;
      }
      .suggestions span {
        display: block;
        overflow: hidden;
        padding: var(--uui-size-space-2);
        text-overflow: ellipsis;
        white-space: nowrap;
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
    "umbfy-content-studio-page-picture": ContentStudioPagePictureElement;
  }
}
