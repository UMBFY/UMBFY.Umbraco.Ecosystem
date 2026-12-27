import { css, html, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { ASSIGNEE_PICKER_MODAL, type Assignee } from "../services/assignee-picker-modal.token.js";
import { userGroupsLabel } from "../services/assignee-picker.model.js";

/** Shows the chosen assignee and opens the user sidebar. Fires `assignee-change` with the user, or undefined. */
@customElement("umbfy-assignee-input")
export class AssigneeInputElement extends UmbLitElement {
  @property({ type: String }) path = "";
  @property({ type: String }) query = "";
  @property({ attribute: false }) selected?: Assignee;
  @property({ type: Boolean }) disabled = false;
  /** The item already has an assignee, so an empty selection keeps that person. */
  @property({ type: Boolean }) reassign = false;

  async #pick(): Promise<void> {
    if (this.disabled) return;
    const { path, query } = this;
    let assignee: Assignee | undefined;
    try {
      assignee = (await umbOpenModal(this, ASSIGNEE_PICKER_MODAL, { data: { path, query, selected: this.selected } }))?.assignee;
    } catch { return; /* Closing the sidebar keeps the current selection. */ }
    // Access was checked for the item and field the sidebar was opened for.
    if (assignee && this.isConnected && path === this.path && query === this.query) this.#change(assignee);
  }

  #change(assignee?: Assignee): void {
    this.dispatchEvent(new CustomEvent("assignee-change", { detail: assignee, bubbles: true, composed: true }));
  }

  override render() {
    const selected = this.selected;
    if (!selected) return html`<uui-button class="add" look="placeholder" label=${this.reassign ? "Change assignee" : "Add assignee"}
      ?disabled=${this.disabled} @click=${() => void this.#pick()}></uui-button>`;
    return html`<uui-ref-node-user name=${selected.displayName} detail=${userGroupsLabel(selected)} standalone readonly>
      <uui-action-bar slot="actions">
        <uui-button label="Change assignee" ?disabled=${this.disabled} @click=${() => void this.#pick()}>Change</uui-button>
        <uui-button label=${"Remove assignee " + selected.displayName} ?disabled=${this.disabled} @click=${() => this.#change()}>Remove</uui-button>
      </uui-action-bar>
    </uui-ref-node-user>`;
  }

  static override styles = css`
    :host { display: block; margin: 8px 0; }
    .add { width: 100%; }
  `;
}
