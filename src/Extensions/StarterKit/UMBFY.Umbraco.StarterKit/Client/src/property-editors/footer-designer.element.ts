import { css, html, customElement, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { FOOTER_CHOICES, footerDefault } from "../shared/footer-design.js";
import { startFooterFromStyle, type FooterBuilderStartResult } from "../api/footer-builder.api.js";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { UmbfyChoiceDesignerElement, type ChoiceGroup } from "./choice-designer.base.js";

type BuilderStep = "idle" | "confirm" | "working" | "done" | "exists" | "error";

/**
 * Footer Design (SK-08.4.5): fine-tunes the chosen Footer Style on Website Settings › Footer or a
 * Footer node. Like the Header Design, a Footer node's design replaces the website's.
 */
@customElement("umbfy-sk-footer-designer")
export class UmbfySkFooterDesignerElement extends UmbfyChoiceDesignerElement {
  protected readonly catalog = FOOTER_CHOICES;
  protected readonly intro = html`The <strong>Footer Style</strong> sets the layout; fine-tune it here. <em>Default</em> keeps the style as designed.`;
  protected readonly groups: ChoiceGroup[] = [
    {
      title: "Columns & spacing",
      options: [
        { option: "columns", label: "Link columns per row", help: "On desktop. Automatic fits as many as there is room for." },
        { option: "columnGap", label: "Space between columns" },
        { option: "width", label: "Width" },
        { option: "spacing", label: "Space above and below" },
      ],
    },
    {
      title: "Look",
      options: [
        { option: "background", label: "Background", help: "Light and Soft grey show your logo in its own colours." },
        { option: "text", label: "Link contrast" },
        { option: "divider", label: "Line above the copyright" },
        { option: "border", label: "Top edge" },
        { option: "shape", label: "Shape" },
        { option: "headings", label: "Column titles" },
        {
          option: "logo",
          label: "Logo on dark backgrounds",
          help: "Automatic shows the Logo for Dark Backgrounds (Site Settings › Company) if there is one, otherwise the logo in white.",
        },
      ],
    },
    {
      title: "Call to action & social",
      options: [
        { option: "cta", label: "Call to action", help: "How the Call to Action Heading, Text and Buttons appear." },
        { option: "social", label: "Social links" },
      ],
    },
    {
      title: "Phones",
      options: [{ option: "stacking", label: "Link columns on phones" }],
    },
  ];

  @state() private _step: BuilderStep = "idle";
  @state() private _result?: FooterBuilderStartResult;
  @state() private _error?: string;
  #documentKey?: string;
  #getConfig?: StarterKitAuthConfigProvider;

  constructor() {
    super();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (workspace) => {
      this.#documentKey = workspace?.getUnique() ?? undefined;
    });
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (auth) this.#getConfig = async () => auth.getOpenApiConfiguration();
    });
  }

  protected defaultLabel(option: string): string {
    return footerDefault(option);
  }

  override render() {
    return html`${super.render()}${this.#builder()}`;
  }

  /** SK-08.6: turn this footer into a Custom Footer Layout (rows of blocks) built from the current style. */
  #builder() {
    if (!this.#documentKey) return nothing;
    return html`<section class="fb" aria-labelledby="fb-title">
      <p class="cd-label" id="fb-title">Build it yourself</p>
      <p class="cd-help">
        Want to move and restyle every part? Turn this footer into a <strong>Custom Footer Layout</strong>: rows of blocks
        with their own background and spacing. Your current style and content are copied into it as a starting point.
      </p>
      ${this.#builderBody()}
    </section>`;
  }

  #builderBody() {
    switch (this._step) {
      case "confirm":
        return html`<p class="cd-help fb-warn">This saves the footer (not published). Save your other changes on this page first: they are reloaded from the last save.</p>
          <div class="fb-actions">
            <uui-button look="primary" label="Create the custom footer" @click=${() => this.#start(false)}></uui-button>
            <uui-button look="secondary" label="Cancel" @click=${() => (this._step = "idle")}></uui-button>
          </div>`;
      case "working":
        return html`<uui-loader-bar></uui-loader-bar>`;
      case "done":
        return html`<div class="fb-ok" role="status">
            <p><strong>${this._result?.message}</strong></p>
            ${this._result?.rows.length ? html`<ul>${this._result.rows.map((r) => html`<li>${r}</li>`)}</ul>` : nothing}
          </div>
          <uui-button look="primary" label="Reload to see it" @click=${() => location.reload()}></uui-button>`;
      case "exists":
        return html`<p class="cd-help fb-warn" role="status">${this._result?.message}</p>
          <div class="fb-actions">
            <uui-button look="primary" color="danger" label="Replace the custom footer" @click=${() => this.#start(true)}></uui-button>
            <uui-button look="secondary" label="Keep it" @click=${() => (this._step = "idle")}></uui-button>
          </div>`;
      case "error":
        return html`<p class="cd-help fb-warn" role="alert">${this._error}</p>
          <uui-button look="secondary" label="Try again" @click=${() => (this._step = "confirm")}></uui-button>`;
      default:
        return html`<uui-button look="outline" label="Build a custom footer from this style" @click=${() => (this._step = "confirm")}></uui-button>`;
    }
  }

  async #start(replace: boolean): Promise<void> {
    if (!this.#getConfig || !this.#documentKey) return;
    this._step = "working";
    try {
      this._result = await startFooterFromStyle(this.#getConfig, this.#documentKey, replace);
      this._step = this._result.created ? "done" : "exists";
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "The custom footer could not be created. Save the page and try again.";
      this._step = "error";
    }
  }

  static override styles = css`
      ${UmbfyChoiceDesignerElement.styles}
      .fb { margin-top: 12px; padding: 12px 14px; border: 1px dashed var(--uui-color-border-emphasis); border-radius: 10px; display: grid; gap: 8px; justify-items: start; }
      .fb p { margin: 0; }
      .fb-actions { display: flex; gap: 8px; flex-wrap: wrap; }
      .fb-warn { color: var(--uui-color-text); }
      .fb-ok ul { margin: 4px 0 0; padding-left: 18px; font-size: 13px; }
    `;
}

export default UmbfySkFooterDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-footer-designer": UmbfySkFooterDesignerElement;
  }
}
