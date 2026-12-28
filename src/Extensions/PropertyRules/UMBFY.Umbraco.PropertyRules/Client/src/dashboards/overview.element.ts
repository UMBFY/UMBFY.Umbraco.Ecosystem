/**
 * The Settings-section overview: every problem the validator finds across every stored
 * rule, in one place.
 *
 * This exists because rules live on the content type they are about, so an administrator
 * has no other way to see that one of forty element types holds a rule that can no longer
 * resolve a property. It reports only. Nothing here repairs, disables or deletes a rule.
 *
 * The package deliberately adds no top-level backoffice section of its own: this is a
 * dashboard inside Settings, where content type configuration already lives.
 */

import { css, customElement, html, nothing, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";

import type { UmbfyApiConfiguration } from "../api/http.js";
import { getDiagnostics } from "../api/management.js";
import type { RuleDiagnosticModel } from "../api/wire-types.js";

interface RuleGroup {
  readonly key: string;
  readonly ruleName: string;
  readonly entries: readonly RuleDiagnosticModel[];
}

@customElement("umbfy-property-rules-overview")
export class UmbfyPropertyRulesOverviewElement extends UmbLitElement {
  @state()
  private _diagnostics: readonly RuleDiagnosticModel[] = [];

  @state()
  private _loading = true;

  @state()
  private _failed = false;

  #abort = new AbortController();

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    super.disconnectedCallback();
    this.#abort.abort();
  }

  async #load(): Promise<void> {
    this._loading = true;
    this._failed = false;

    try {
      this._diagnostics = await getDiagnostics(async () => {
        const auth = await this.getContext(UMB_AUTH_CONTEXT);
        return auth === undefined ? ({} as UmbfyApiConfiguration) : auth.getOpenApiConfiguration();
      }, this.#abort.signal);
    } catch {
      if (!this.#abort.signal.aborted) {
        this._failed = true;
      }
    } finally {
      this._loading = false;
    }
  }

  /** Grouped by rule, errors first, so the rules that need attention are at the top. */
  private get _groups(): readonly RuleGroup[] {
    const groups = new Map<string, RuleDiagnosticModel[]>();

    for (const entry of this._diagnostics) {
      const key = entry.ruleId ?? entry.contentTypeKey ?? "";
      const existing = groups.get(key);
      if (existing === undefined) {
        groups.set(key, [entry]);
      } else {
        existing.push(entry);
      }
    }

    const severityRank = (entries: readonly RuleDiagnosticModel[]): number =>
      entries.some((entry) => entry.severity === "error") ? 0 : 1;

    return [...groups.entries()]
      .map(([key, entries]) => ({
        key,
        ruleName: entries[0]?.ruleName ?? "",
        entries,
      }))
      .sort(
        (left, right) =>
          severityRank(left.entries) - severityRank(right.entries)
          || left.ruleName.localeCompare(right.ruleName),
      );
  }

  override render() {
    const errors = this._diagnostics.filter((entry) => entry.severity === "error").length;
    const warnings = this._diagnostics.length - errors;

    return html`
      <header>
        <div>
          <h1>${this.localize.term("umbfyPropertyRules_overviewHeadline")}</h1>
          <p>${this.localize.term("umbfyPropertyRules_overviewHint")}</p>
        </div>
        <uui-button
          look="outline"
          label=${this.localize.term("umbfyPropertyRules_refresh")}
          @click=${() => void this.#load()}
        ></uui-button>
      </header>
      <uui-box>
        ${this._loading
          ? html`<uui-loader></uui-loader>`
          : this._failed
            ? html`<p><umb-localize key="umbfyPropertyRules_loadFailed"></umb-localize></p>`
            : this.#renderBody(errors, warnings)}
      </uui-box>
    `;
  }

  #renderBody(errors: number, warnings: number) {
    if (this._diagnostics.length === 0) {
      return html`<p class="ok">
        <uui-icon name="icon-check"></uui-icon>
        <umb-localize key="umbfyPropertyRules_noProblems"></umb-localize>
      </p>`;
    }

    return html`
      <p class="counts">
        <span>${this.localize.term("umbfyPropertyRules_errorCount", errors)}</span>
        <span>${this.localize.term("umbfyPropertyRules_warningCount", warnings)}</span>
      </p>

      ${repeat(
        this._groups,
        (group) => group.key,
        (group) => html`
          <div class="group">
            <h4>${group.ruleName === "" ? this.localize.term("umbfyPropertyRules_name") : group.ruleName}</h4>
            <ul>
              ${repeat(
                group.entries,
                (entry, index) => `${entry.code}:${index}`,
                (entry) => html`
                  <li class=${entry.severity === "error" ? "is-error" : "is-warning"}>
                    <span class="severity">
                      <umb-localize
                        key=${entry.severity === "error"
                          ? "umbfyPropertyRules_severityError"
                          : "umbfyPropertyRules_severityWarning"}
                      ></umb-localize>
                    </span>
                    <span>${entry.message}</span>
                    ${entry.propertyAlias === null || entry.propertyAlias === undefined
                      ? nothing
                      : html`<code>${entry.propertyAlias}</code>`}
                  </li>
                `,
              )}
            </ul>
          </div>
        `,
      )}
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
        box-sizing: border-box;
        max-width: 80rem;
        margin-inline: auto;
        padding: var(--uui-size-space-6);
      }

      header {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-4);
        margin-bottom: var(--uui-size-space-5);
      }

      h1 {
        margin: 0;
        font-size: var(--uui-type-h3-size);
        line-height: 1.3;
      }

      header p {
        margin: var(--uui-size-space-1) 0 0;
        max-width: 48rem;
        color: var(--uui-color-text-alt);
      }

      .counts {
        display: flex;
        gap: var(--uui-size-space-4);
        font-weight: bold;
      }

      .ok {
        margin: 0;
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
      }

      .group {
        margin-bottom: var(--uui-size-space-4);
      }

      .group h4 {
        margin: 0 0 var(--uui-size-space-2);
      }

      ul {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
      }

      li {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
      }

      /* Severity is named in words, never signalled by colour alone. */
      .severity {
        font-weight: bold;
      }

      .is-error .severity {
        color: var(--uui-color-danger);
      }

      .is-warning .severity {
        color: var(--uui-color-warning-contrast);
      }

      code {
        font-family: var(--uui-font-monospace, monospace);
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

export { UmbfyPropertyRulesOverviewElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-property-rules-overview": UmbfyPropertyRulesOverviewElement;
  }
}
