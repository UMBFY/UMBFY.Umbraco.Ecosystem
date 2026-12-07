/**
 * The `Property Rules` workspace view on a Document Type or Element Type editor.
 *
 * Deliberately placed here rather than behind a new top-level backoffice section: rules
 * belong to a content type, and an administrator editing that content type should not have
 * to go somewhere else to see them.
 */

import {
  css,
  customElement,
  html,
  nothing,
  repeat,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";

import type { UmbfyApiConfiguration } from "../api/http.js";
import {
  deleteRule,
  duplicateRule,
  getContentTypeSchema,
  listRules,
  setRuleEnabled,
} from "../api/management.js";
import { invalidateRuleCache } from "../api/rule-repository.js";
import type {
  ContentTypeSchemaResponseModel,
  PropertyRuleResponseModel,
  RuleDiagnosticModel,
} from "../api/wire-types.js";
import { UMBFY_PROPERTY_RULES_RULE_EDITOR_MODAL } from "../modals/rule-editor.modal.token.js";

type StatusFilter = "all" | "enabled" | "disabled";

@customElement("umbfy-property-rules-rule-list")
export class UmbfyPropertyRulesRuleListElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _contentTypeKey?: string;
  @state() private _schema?: ContentTypeSchemaResponseModel;
  @state() private _rules: readonly PropertyRuleResponseModel[] = [];
  @state() private _diagnostics: readonly RuleDiagnosticModel[] = [];
  @state() private _search = "";
  @state() private _status: StatusFilter = "all";

  #abort?: AbortController;

  constructor() {
    super();

    this.consumeContext(UMB_WORKSPACE_CONTEXT, (context) => {
      // Element Types are Document Types with the isElement flag, so one view serves both.
      const unique = (context as { getUnique?: () => string | undefined } | undefined)?.getUnique?.();
      if (unique === undefined || unique === this._contentTypeKey) {
        return;
      }
      this._contentTypeKey = unique;
      void this.#load();
    });
  }

  async #configuration(): Promise<UmbfyApiConfiguration> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    return auth === undefined ? {} : auth.getOpenApiConfiguration();
  }

  async #load(): Promise<void> {
    const contentTypeKey = this._contentTypeKey;
    if (contentTypeKey === undefined) {
      return;
    }

    this.#abort?.abort();
    this.#abort = new AbortController();
    const signal = this.#abort.signal;

    this._loading = true;
    this._error = false;

    try {
      const configuration = () => this.#configuration();

      const [schema, rules] = await Promise.all([
        getContentTypeSchema(configuration, contentTypeKey, signal),
        listRules(configuration, { contentTypeKey, take: 200, signal }),
      ]);

      if (signal.aborted) {
        return;
      }

      this._schema = schema;
      this._rules = rules.items;
    } catch (error) {
      if (signal.aborted) {
        return;
      }
      // The status is enough to act on and a body could echo content; see http.ts.
      this._error = true;
      this._schema = undefined;
      this._rules = [];
      console.warn("[UMBFY Property Rules] Could not load the rules for this content type.", error);
    } finally {
      if (!signal.aborted) {
        this._loading = false;
      }
    }
  }

  private get _visibleRules(): readonly PropertyRuleResponseModel[] {
    const term = this._search.trim().toLowerCase();

    return this._rules.filter((rule) => {
      if (this._status === "enabled" && !rule.enabled) return false;
      if (this._status === "disabled" && rule.enabled) return false;
      if (term === "") return true;

      return (
        rule.name.toLowerCase().includes(term)
        || (rule.description ?? "").toLowerCase().includes(term)
        || rule.conditionSummary.toLowerCase().includes(term)
        || rule.targetAliases.some((alias) => alias.toLowerCase().includes(term))
      );
    });
  }

  #diagnosticsFor(ruleId: string): readonly RuleDiagnosticModel[] {
    return this._diagnostics.filter((diagnostic) => diagnostic.ruleId === ruleId);
  }

  async #notify(message: string, colour: "positive" | "warning" | "danger"): Promise<void> {
    const notifications = await this.getContext(UMB_NOTIFICATION_CONTEXT);
    notifications?.peek(colour, { data: { message } });
  }

  async #openEditor(rule?: PropertyRuleResponseModel): Promise<void> {
    const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    if (modalManager === undefined || this._contentTypeKey === undefined) {
      return;
    }

    const modal = modalManager.open(this, UMBFY_PROPERTY_RULES_RULE_EDITOR_MODAL, {
      data: {
        contentTypeKey: this._contentTypeKey,
        ruleId: rule?.id,
      },
    });

    const result = await modal.onSubmit().catch(() => undefined);
    if (result === undefined) {
      return;
    }

    // A saved rule must reach open content editors too, not only this list.
    invalidateRuleCache(this._contentTypeKey);
    await this.#load();
  }

  async #toggleEnabled(rule: PropertyRuleResponseModel): Promise<void> {
    try {
      await setRuleEnabled(() => this.#configuration(), rule.id, !rule.enabled);
      invalidateRuleCache(rule.contentTypeKey);
      await this.#load();
    } catch {
      await this.#notify(this.localize.term("umbfyPropertyRules_saveFailed"), "danger");
    }
  }

  async #duplicate(rule: PropertyRuleResponseModel): Promise<void> {
    try {
      await duplicateRule(() => this.#configuration(), rule.id);
      // The server creates the copy disabled, so nothing changes for editors until an
      // administrator turns it on deliberately.
      await this.#notify(this.localize.term("umbfyPropertyRules_duplicatedDisabled"), "positive");
      invalidateRuleCache(rule.contentTypeKey);
      await this.#load();
    } catch {
      await this.#notify(this.localize.term("umbfyPropertyRules_saveFailed"), "danger");
    }
  }

  async #confirmDelete(rule: PropertyRuleResponseModel): Promise<void> {
    const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    if (modalManager === undefined) {
      return;
    }

    const { UMB_CONFIRM_MODAL } = await import("@umbraco-cms/backoffice/modal");

    const confirmed = await modalManager
      .open(this, UMB_CONFIRM_MODAL, {
        data: {
          headline: this.localize.term("umbfyPropertyRules_deleteHeadline"),
          content: this.localize.term("umbfyPropertyRules_deleteContent", rule.name),
          color: "danger",
          confirmLabel: this.localize.term("general_delete"),
        },
      })
      .onSubmit()
      .then(() => true)
      .catch(() => false);

    if (!confirmed) {
      return;
    }

    try {
      await deleteRule(() => this.#configuration(), rule.id);
      invalidateRuleCache(rule.contentTypeKey);
      await this.#load();
    } catch {
      await this.#notify(this.localize.term("umbfyPropertyRules_deleteFailed"), "danger");
    }
  }

  override render() {
    if (this._loading) {
      return html`<uui-box><uui-loader></uui-loader></uui-box>`;
    }

    if (this._error) {
      return html`
        <uui-box>
          <umb-localize key="umbfyPropertyRules_loadFailed"></umb-localize>
          <uui-button
            slot="header-actions"
            look="secondary"
            label=${this.localize.term("general_retry")}
            @click=${() => void this.#load()}></uui-button>
        </uui-box>
      `;
    }

    return html`
      <uui-box headline=${this.localize.term("umbfyPropertyRules_name")}>
        <div slot="header-actions">
          <uui-button
            look="primary"
            color="positive"
            label=${this.localize.term("umbfyPropertyRules_createRule")}
            @click=${() => void this.#openEditor()}>
            <uui-icon name="icon-add"></uui-icon>
            ${this.localize.term("umbfyPropertyRules_createRule")}
          </uui-button>
        </div>

        <p class="intro">${this.localize.term("umbfyPropertyRules_description")}</p>

        ${this.#renderMandatoryWarning()}
        ${this._rules.length === 0 ? this.#renderEmpty() : this.#renderList()}
      </uui-box>
    `;
  }

  /**
   * The trap worth warning about before an author hits it: a property the content type
   * marks Mandatory cannot be hidden without making the document unpublishable.
   */
  #renderMandatoryWarning() {
    const mandatoryTargets = new Set(
      this._rules
        .flatMap((rule) => rule.specification?.targets ?? [])
        .filter((target) => target.onMatch?.visibility === "hide" || target.onMismatch?.visibility === "hide")
        .map((target) => target.propertyKey),
    );

    const clashing = (this._schema?.properties ?? []).filter(
      (candidate) => candidate.isMandatory && mandatoryTargets.has(candidate.key),
    );

    if (clashing.length === 0) {
      return nothing;
    }

    return html`
      <div class="banner" role="alert">
        <uui-icon name="icon-alert"></uui-icon>
        <span>
          ${this.localize.term(
            "umbfyPropertyRules_mandatoryClash",
            clashing.map((candidate) => candidate.name).join(", "),
          )}
        </span>
      </div>
    `;
  }

  #renderEmpty() {
    return html`
      <div class="empty">
        <p>${this.localize.term("umbfyPropertyRules_noRulesYet")}</p>
      </div>
    `;
  }

  #renderList() {
    const visible = this._visibleRules;

    return html`
      <div class="toolbar">
        <uui-input
          type="search"
          .value=${this._search}
          label=${this.localize.term("umbfyPropertyRules_searchRules")}
          placeholder=${this.localize.term("umbfyPropertyRules_searchRules")}
          @input=${(event: Event) => {
            this._search = (event.target as HTMLInputElement).value ?? "";
          }}></uui-input>

        <uui-select
          label=${this.localize.term("umbfyPropertyRules_status")}
          .value=${this._status}
          .options=${[
            { name: this.localize.term("umbfyPropertyRules_statusAll"), value: "all", selected: this._status === "all" },
            {
              name: this.localize.term("umbfyPropertyRules_statusEnabled"),
              value: "enabled",
              selected: this._status === "enabled",
            },
            {
              name: this.localize.term("umbfyPropertyRules_statusDisabled"),
              value: "disabled",
              selected: this._status === "disabled",
            },
          ]}
          @change=${(event: Event) => {
            this._status = ((event.target as HTMLSelectElement).value as StatusFilter) ?? "all";
          }}></uui-select>

        <span class="count" aria-live="polite">
          ${this.localize.term("umbfyPropertyRules_ruleCount", visible.length, this._rules.length)}
        </span>
      </div>

      ${visible.length === 0
        ? html`<p class="empty">${this.localize.term("umbfyPropertyRules_noRulesMatch")}</p>`
        : html`<uui-ref-list>
            ${repeat(
              visible,
              (rule) => rule.id,
              (rule) => this.#renderRule(rule),
            )}
          </uui-ref-list>`}
    `;
  }

  #renderRule(rule: PropertyRuleResponseModel) {
    const problems = this.#diagnosticsFor(rule.id);
    const errors = problems.filter((problem) => problem.severity === "error");
    const warnings = problems.filter((problem) => problem.severity === "warning");

    return html`
      <uui-ref-node
        name=${rule.name}
        detail=${rule.conditionSummary}
        ?disabled=${!rule.enabled}
        @open=${() => void this.#openEditor(rule)}>
        <uui-icon slot="icon" name=${rule.enabled ? "icon-settings" : "icon-block"}></uui-icon>

        <div slot="tag" class="tags">
          <!-- Status is given in words as well as by the tag colour. -->
          <uui-tag color=${rule.enabled ? "positive" : "default"} look=${rule.enabled ? "primary" : "secondary"}>
            ${this.localize.term(
              rule.enabled ? "umbfyPropertyRules_statusEnabled" : "umbfyPropertyRules_statusDisabled",
            )}
          </uui-tag>
          <uui-tag look="secondary" title=${this.localize.term("umbfyPropertyRules_priorityHint")}>
            ${this.localize.term("umbfyPropertyRules_priorityLabel", rule.priority)}
          </uui-tag>
          ${rule.targetAliases.length > 0
            ? html`<uui-tag look="placeholder">${rule.targetAliases.join(", ")}</uui-tag>`
            : nothing}
          ${errors.length > 0
            ? html`<uui-tag color="danger" look="primary">
                <uui-icon name="icon-alert"></uui-icon>
                ${this.localize.term("umbfyPropertyRules_errorCount", errors.length)}
              </uui-tag>`
            : nothing}
          ${warnings.length > 0
            ? html`<uui-tag color="warning" look="primary">
                <uui-icon name="icon-alert"></uui-icon>
                ${this.localize.term("umbfyPropertyRules_warningCount", warnings.length)}
              </uui-tag>`
            : nothing}
        </div>

        <uui-action-bar slot="actions">
          <uui-button
            label=${this.localize.term(
              rule.enabled ? "umbfyPropertyRules_disable" : "umbfyPropertyRules_enable",
            )}
            @click=${() => void this.#toggleEnabled(rule)}>
            <uui-icon name=${rule.enabled ? "icon-block" : "icon-check"}></uui-icon>
          </uui-button>
          <uui-button
            label=${this.localize.term("umbfyPropertyRules_duplicate")}
            @click=${() => void this.#duplicate(rule)}>
            <uui-icon name="icon-documents"></uui-icon>
          </uui-button>
          <uui-button
            color="danger"
            label=${this.localize.term("general_delete")}
            @click=${() => void this.#confirmDelete(rule)}>
            <uui-icon name="icon-trash"></uui-icon>
          </uui-button>
        </uui-action-bar>
      </uui-ref-node>
    `;
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
        padding: var(--uui-size-layout-1);
      }

      .intro {
        margin-top: 0;
        color: var(--uui-color-text-alt);
      }

      .banner {
        display: flex;
        align-items: flex-start;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-4);
        margin-bottom: var(--uui-size-space-4);
        border-left: 4px solid var(--uui-color-warning-standalone);
        background: var(--uui-color-warning);
        color: var(--uui-color-warning-contrast);
        border-radius: var(--uui-border-radius);
      }

      .toolbar {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
        margin-bottom: var(--uui-size-space-4);
      }

      .toolbar uui-input {
        flex: 1;
      }

      .count {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        white-space: nowrap;
      }

      .tags {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .empty {
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

export default UmbfyPropertyRulesRuleListElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-property-rules-rule-list": UmbfyPropertyRulesRuleListElement;
  }
}
