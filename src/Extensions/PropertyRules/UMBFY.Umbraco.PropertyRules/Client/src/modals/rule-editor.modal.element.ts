/**
 * The rule editor: create or edit one rule on a Document Type or Element Type.
 *
 * Shape of the UI, and why:
 *
 * - Three axes -- visibility, validation and editability -- are three separate controls on
 *   each branch, never a combined preset. An author who wants "show but keep read-only"
 *   must not have to find a preset that happens to mean that.
 * - Both branches are always editable, because a rule that only acted on match would leave
 *   a property hidden for good once its condition turned false.
 * - Properties are chosen through the searchable picker, not a long native dropdown.
 * - Operators offered for a condition are only those the chosen property's editor supports;
 *   the list comes from the schema endpoint, so the server decides what is applicable.
 * - The server validator runs while the author types and its findings are shown in place.
 *   It reports; it never repairs, and it never blocks a save on a warning.
 * - Advanced sections stay collapsed until asked for, so the common rule is a short form.
 * - Every string comes from the localization files.
 */

import { css, customElement, html, nothing, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";

import type { UmbfyApiConfiguration } from "../api/http.js";
import { UmbfyPropertyRulesApiError } from "../api/http.js";
import {
  createRule,
  getContentTypeSchema,
  getRule,
  updateRule,
  validateRule,
} from "../api/management.js";
import { invalidateRuleCache } from "../api/rule-repository.js";
import { mapRule } from "../api/rule-mapper.js";
import type {
  ContentTypeSchemaResponseModel,
  PropertyDefinitionModel,
  PropertyRuleResponseModel,
  RuleDiagnosticModel,
} from "../api/wire-types.js";
import { lookupFrom, resolveRules } from "../evaluation/resolve.js";
import type { ResolvedPropertyState } from "../evaluation/types.js";
import {
  applyOperator,
  canSave,
  newCondition,
  newDraft,
  newTarget,
  toDraft,
  toWriteModel,
  valueArity,
} from "./rule-draft.js";
import type { DraftActions, DraftCondition, DraftTarget, RuleDraft } from "./rule-draft.js";
import type { UmbfyRuleEditorModalData, UmbfyRuleEditorModalValue } from "./rule-editor.modal.token.js";
import "../components/property-picker.element.js";
import { UmbfyPropertySelectionChangeEvent } from "../components/property-picker.element.js";

/** How long to wait after the last keystroke before asking the server to validate. */
const VALIDATE_DEBOUNCE_MS = 400;

type PickerRequest =
  | { readonly kind: "condition"; readonly rowId: string }
  | { readonly kind: "target"; readonly rowId: string };

const VISIBILITY_CHOICES = ["noChange", "show", "hide"] as const;
const VALIDATION_CHOICES = ["noChange", "required", "optional"] as const;
const EDITABILITY_CHOICES = ["noChange", "editable", "disabled", "readOnly"] as const;

@customElement("umbfy-property-rules-rule-editor")
export class UmbfyPropertyRulesRuleEditorElement extends UmbModalBaseElement<
  UmbfyRuleEditorModalData,
  UmbfyRuleEditorModalValue
> {
  @state()
  private _draft?: RuleDraft;

  @state()
  private _schema?: ContentTypeSchemaResponseModel;

  @state()
  private _diagnostics: readonly RuleDiagnosticModel[] = [];

  @state()
  private _loading = true;

  @state()
  private _saving = false;

  /** A load or save failure, as a localization key. */
  @state()
  private _failure?: string;

  @state()
  private _picker?: PickerRequest;

  @state()
  private _showAdvanced = false;

  @state()
  private _showPreview = false;

  /** Test values the author typed into the preview, by property key. */
  @state()
  private _previewValues: Record<string, string> = {};

  #abort = new AbortController();
  #validateAbort = new AbortController();
  #validateTimer?: ReturnType<typeof setTimeout>;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    super.disconnectedCallback();
    this.#abort.abort();
    this.#validateAbort.abort();
    if (this.#validateTimer !== undefined) {
      clearTimeout(this.#validateTimer);
    }
  }

  async #configuration(): Promise<UmbfyApiConfiguration> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    return auth === undefined ? {} : auth.getOpenApiConfiguration();
  }

  async #load(): Promise<void> {
    const data = this.data;
    if (data === undefined) {
      this._loading = false;
      return;
    }

    const configuration = (): Promise<UmbfyApiConfiguration> => this.#configuration();
    const signal = this.#abort.signal;

    try {
      const [schema, existing] = await Promise.all([
        getContentTypeSchema(configuration, data.contentTypeKey, signal),
        data.ruleId === undefined
          ? Promise.resolve(undefined)
          : getRule(configuration, data.ruleId, signal),
      ]);

      this._schema = schema;
      this._draft = existing === undefined ? newDraft(data.contentTypeKey) : toDraft(existing);
      this._loading = false;
      this.#scheduleValidation();
    } catch (error) {
      if (signal.aborted) {
        return;
      }
      this._loading = false;
      this._failure = error instanceof UmbfyPropertyRulesApiError ? "loadFailed" : "loadFailed";
    }
  }

  // --- draft editing -------------------------------------------------------------------

  #patch(change: Partial<RuleDraft>): void {
    if (this._draft === undefined) {
      return;
    }
    this._draft = { ...this._draft, ...change };
    this.#scheduleValidation();
  }

  #patchCondition(rowId: string, change: Partial<DraftCondition>): void {
    if (this._draft === undefined) {
      return;
    }
    this.#patch({
      conditions: this._draft.conditions.map((condition) =>
        condition.rowId === rowId ? { ...condition, ...change } : condition,
      ),
    });
  }

  #patchTarget(rowId: string, change: Partial<DraftTarget>): void {
    if (this._draft === undefined) {
      return;
    }
    this.#patch({
      targets: this._draft.targets.map((target) =>
        target.rowId === rowId ? { ...target, ...change } : target,
      ),
    });
  }

  #patchActions(rowId: string, branch: "onMatch" | "onMismatch", change: Partial<DraftActions>): void {
    const target = this._draft?.targets.find((candidate) => candidate.rowId === rowId);
    if (target === undefined) {
      return;
    }
    this.#patchTarget(rowId, { [branch]: { ...target[branch], ...change } } as Partial<DraftTarget>);
  }

  /**
   * Looks up a key that is only known at runtime. `localize.term` types a literal key
   * against its parameter list, which a key built from a choice name cannot satisfy; none
   * of these strings takes a parameter.
   */
  #term(key: string): string {
    return this.localize.term(key);
  }

  #property(key: string): PropertyDefinitionModel | undefined {
    return this._schema?.properties.find((candidate) => candidate.key === key);
  }

  /** Applies a property choice from the picker to whichever row asked for it. */
  #applyPick(key: string): void {
    const request = this._picker;
    const property = this.#property(key);
    if (request === undefined || property === undefined || this._draft === undefined) {
      return;
    }

    if (request.kind === "condition") {
      const condition = this._draft.conditions.find((candidate) => candidate.rowId === request.rowId);
      if (condition !== undefined) {
        // Keep the operator when the new property's editor still supports it, so changing
        // the property does not silently reset a comparison the author set up.
        const operator = property.operators.includes(condition.operator)
          ? condition.operator
          : newCondition(property).operator;

        const next = applyOperator(condition, operator);
        this.#patchCondition(request.rowId, {
          ...next,
          propertyKey: property.key,
          propertyAlias: property.alias,
        });
      }
    } else {
      this.#patchTarget(request.rowId, { propertyKey: property.key, propertyAlias: property.alias });
    }

    this._picker = undefined;
  }

  // --- server validation ---------------------------------------------------------------

  #scheduleValidation(): void {
    if (this.#validateTimer !== undefined) {
      clearTimeout(this.#validateTimer);
    }
    this.#validateTimer = setTimeout(() => void this.#validate(), VALIDATE_DEBOUNCE_MS);
  }

  async #validate(): Promise<void> {
    const draft = this._draft;
    if (draft === undefined) {
      return;
    }

    this.#validateAbort.abort();
    this.#validateAbort = new AbortController();
    const signal = this.#validateAbort.signal;

    try {
      this._diagnostics = await validateRule(
        () => this.#configuration(),
        toWriteModel(draft),
        signal,
      );
    } catch {
      // A failed validation call must not block editing; the save path validates again and
      // the server is authoritative either way.
      if (!signal.aborted) {
        this._diagnostics = [];
      }
    }
  }

  // --- saving --------------------------------------------------------------------------

  async #save(): Promise<void> {
    const draft = this._draft;
    if (draft === undefined || !canSave(draft) || this._saving) {
      return;
    }

    this._saving = true;
    this._failure = undefined;

    try {
      const configuration = (): Promise<UmbfyApiConfiguration> => this.#configuration();
      const body = toWriteModel(draft);
      const result = draft.id === undefined
        ? await createRule(configuration, body)
        : await updateRule(configuration, draft.id, body);

      this._diagnostics = result.diagnostics;

      if (result.rule === null || result.rule === undefined) {
        // The server rejected the rule. Its diagnostics are already on screen.
        this._saving = false;
        return;
      }

      invalidateRuleCache(draft.contentTypeKey);
      this.value = { ruleId: result.rule.id };
      this._submitModal();
    } catch (error) {
      this._saving = false;
      this._failure = error instanceof UmbfyPropertyRulesApiError && error.status === 409
        ? "saveConflict"
        : "saveFailed";
    }
  }

  // --- preview -------------------------------------------------------------------------

  /** The rule as the evaluator sees it, so the preview uses the shipped engine, not a copy. */
  private get _previewStates(): Map<string, ResolvedPropertyState> {
    const draft = this._draft;
    if (draft === undefined) {
      return new Map();
    }

    const written = toWriteModel({ ...draft, id: draft.id ?? "00000000-0000-0000-0000-000000000000" });
    const rule = mapRule(written as unknown as PropertyRuleResponseModel);

    const values = new Map<string, unknown>(
      Object.entries(this._previewValues).filter(([, value]) => value !== ""),
    );

    return resolveRules([rule], lookupFrom(values));
  }

  // --- rendering -----------------------------------------------------------------------

  override render() {
    return html`
      <umb-body-layout headline=${this.localize.term(
        this._draft?.id === undefined
          ? "umbfyPropertyRules_newRuleHeadline"
          : "umbfyPropertyRules_editRuleHeadline",
      )}>
        ${this._loading
          ? html`<uui-loader></uui-loader>`
          : this._draft === undefined
            ? html`<umb-localize key="umbfyPropertyRules_loadFailed"></umb-localize>`
            : this.#renderForm(this._draft)}
        ${this.#renderActions()}
      </umb-body-layout>
    `;
  }

  #renderActions() {
    const saveable = this._draft !== undefined && canSave(this._draft);

    return html`
      <div slot="actions">
        ${this._failure === undefined
          ? nothing
          : html`<span class="failure"><uui-icon name="icon-alert"></uui-icon>
              <umb-localize key="umbfyPropertyRules_${this._failure}"></umb-localize></span>`}
        <uui-button
          label=${this.localize.term("umbfyPropertyRules_cancel")}
          @click=${() => this._rejectModal()}
        ><umb-localize key="umbfyPropertyRules_cancel"></umb-localize></uui-button>
        <uui-button
          look="primary"
          color="positive"
          ?disabled=${!saveable || this._saving}
          .state=${this._saving ? "waiting" : undefined}
          label=${this.localize.term("umbfyPropertyRules_save")}
          @click=${() => void this.#save()}
        ><umb-localize key="umbfyPropertyRules_save"></umb-localize></uui-button>
      </div>
    `;
  }

  #renderForm(draft: RuleDraft) {
    return html`
      ${this.#renderIdentity(draft)}
      ${this.#renderConditions(draft)}
      ${this.#renderTargets(draft)}
      ${this.#renderDiagnostics()}
      ${this.#renderPreview(draft)}
      ${this.#renderAdvanced(draft)}
    `;
  }

  #renderIdentity(draft: RuleDraft) {
    return html`
      <uui-box headline=${this.localize.term("umbfyPropertyRules_sectionIdentity")}>
        <umb-property-layout
          label=${this.localize.term("umbfyPropertyRules_ruleName")}
          mandatory
        >
          <uui-input
            slot="editor"
            .value=${draft.name}
            placeholder=${this.localize.term("umbfyPropertyRules_ruleNamePlaceholder")}
            label=${this.localize.term("umbfyPropertyRules_ruleName")}
            @input=${(event: Event) =>
              this.#patch({ name: (event.target as HTMLInputElement).value })}
          ></uui-input>
        </umb-property-layout>

        <umb-property-layout
          label=${this.localize.term("umbfyPropertyRules_ruleDescription")}
          description=${this.localize.term("umbfyPropertyRules_ruleDescriptionHint")}
        >
          <uui-textarea
            slot="editor"
            .value=${draft.description}
            label=${this.localize.term("umbfyPropertyRules_ruleDescription")}
            @input=${(event: Event) =>
              this.#patch({ description: (event.target as HTMLTextAreaElement).value })}
          ></uui-textarea>
        </umb-property-layout>

        <umb-property-layout label=${this.localize.term("umbfyPropertyRules_enabled")}>
          <uui-toggle
            slot="editor"
            ?checked=${draft.enabled}
            label=${this.localize.term(
              draft.enabled ? "umbfyPropertyRules_statusEnabled" : "umbfyPropertyRules_statusDisabled",
            )}
            @change=${(event: Event) =>
              this.#patch({ enabled: (event.target as HTMLInputElement).checked })}
          ></uui-toggle>
        </umb-property-layout>
      </uui-box>
    `;
  }

  #renderConditions(draft: RuleDraft) {
    return html`
      <uui-box headline=${this.localize.term("umbfyPropertyRules_sectionConditions")}>
        <p class="hint"><umb-localize key="umbfyPropertyRules_conditionsHint"></umb-localize></p>

        <umb-property-layout
          label=${this.localize.term("umbfyPropertyRules_logic")}
          description=${this.localize.term("umbfyPropertyRules_logicHint")}
        >
          <uui-select
            slot="editor"
            label=${this.localize.term("umbfyPropertyRules_logic")}
            .value=${draft.logic}
            .options=${(["and", "or", "not"] as const).map((value) => ({
              name: this.localize.term(`umbfyPropertyRules_logic_${value}`),
              value,
              selected: draft.logic === value,
            }))}
            @change=${(event: Event) =>
              this.#patch({
                logic: (event.target as HTMLSelectElement).value as RuleDraft["logic"],
              })}
          ></uui-select>
        </umb-property-layout>

        ${draft.conditions.length === 0
          ? html`<p class="empty">
              <umb-localize key="umbfyPropertyRules_noConditions"></umb-localize>
            </p>`
          : html`<div class="rows">
              ${repeat(
                draft.conditions,
                (condition) => condition.rowId,
                (condition) => this.#renderCondition(condition),
              )}
            </div>`}

        <uui-button
          look="placeholder"
          label=${this.localize.term("umbfyPropertyRules_addCondition")}
          @click=${() =>
            this.#patch({ conditions: [...draft.conditions, newCondition(undefined)] })}
        ></uui-button>
      </uui-box>
    `;
  }

  #renderCondition(condition: DraftCondition) {
    const property = this.#property(condition.propertyKey);
    const operators = property?.operators ?? [];
    const arity = valueArity(condition.operator);

    return html`
      <div class="row">
        <div class="row-head">
          ${this.#renderPropertyChooser("condition", condition.rowId, condition.propertyKey, property)}
          <uui-button
            compact
            look="secondary"
            label=${this.localize.term("umbfyPropertyRules_removeCondition")}
            @click=${() =>
              this.#patch({
                conditions: (this._draft?.conditions ?? []).filter(
                  (candidate) => candidate.rowId !== condition.rowId,
                ),
              })}
          ><uui-icon name="icon-trash"></uui-icon></uui-button>
        </div>

        ${property === undefined
          ? nothing
          : html`
              <div class="row-body">
                <uui-select
                  label=${this.localize.term("umbfyPropertyRules_operator")}
                  .value=${condition.operator}
                  .options=${operators.map((operator) => ({
                    name: this.localize.term(`umbfyPropertyRules_op_${operator}`),
                    value: operator,
                    selected: condition.operator === operator,
                  }))}
                  @change=${(event: Event) =>
                    this.#patchCondition(
                      condition.rowId,
                      applyOperator(condition, (event.target as HTMLSelectElement).value),
                    )}
                ></uui-select>

                ${arity === 0
                  ? html`<span class="hint">
                      <umb-localize key="umbfyPropertyRules_noValueNeeded"></umb-localize>
                    </span>`
                  : repeat(
                      Array.from({ length: arity }, (_, index) => index),
                      (index) => index,
                      (index) => html`
                        <uui-input
                          .value=${condition.values[index] ?? ""}
                          label=${this.localize.term(
                            arity === 2
                              ? index === 0
                                ? "umbfyPropertyRules_lowerBound"
                                : "umbfyPropertyRules_upperBound"
                              : "umbfyPropertyRules_comparisonValue",
                          )}
                          placeholder=${this.localize.term(
                            arity === 2
                              ? index === 0
                                ? "umbfyPropertyRules_lowerBound"
                                : "umbfyPropertyRules_upperBound"
                              : "umbfyPropertyRules_comparisonValue",
                          )}
                          @input=${(event: Event) => {
                            const values = [...condition.values];
                            values[index] = (event.target as HTMLInputElement).value;
                            this.#patchCondition(condition.rowId, { values });
                          }}
                        ></uui-input>
                      `,
                    )}
              </div>
            `}
      </div>
    `;
  }

  #renderTargets(draft: RuleDraft) {
    return html`
      <uui-box headline=${this.localize.term("umbfyPropertyRules_sectionTargets")}>
        <p class="hint"><umb-localize key="umbfyPropertyRules_targetsHint"></umb-localize></p>

        ${draft.targets.length === 0
          ? html`<p class="empty"><umb-localize key="umbfyPropertyRules_noTargets"></umb-localize></p>`
          : html`<div class="rows">
              ${repeat(
                draft.targets,
                (target) => target.rowId,
                (target) => this.#renderTarget(target),
              )}
            </div>`}

        <uui-button
          look="placeholder"
          label=${this.localize.term("umbfyPropertyRules_addTarget")}
          @click=${() => this.#patch({ targets: [...draft.targets, newTarget(undefined)] })}
        ></uui-button>
      </uui-box>
    `;
  }

  #renderTarget(target: DraftTarget) {
    const property = this.#property(target.propertyKey);

    return html`
      <div class="row">
        <div class="row-head">
          ${this.#renderPropertyChooser("target", target.rowId, target.propertyKey, property)}
          <uui-button
            compact
            look="secondary"
            label=${this.localize.term("umbfyPropertyRules_removeTarget")}
            @click=${() =>
              this.#patch({
                targets: (this._draft?.targets ?? []).filter(
                  (candidate) => candidate.rowId !== target.rowId,
                ),
              })}
          ><uui-icon name="icon-trash"></uui-icon></uui-button>
        </div>

        ${property === undefined
          ? nothing
          : html`
              ${property.isMandatory
                ? html`<div class="warn">
                    <uui-icon name="icon-alert"></uui-icon>
                    <umb-localize key="umbfyPropertyRules_targetMandatoryWarning"></umb-localize>
                  </div>`
                : nothing}
              <div class="branches">
                ${this.#renderBranch(target, "onMatch")}
                ${this.#renderBranch(target, "onMismatch")}
              </div>
            `}
      </div>
    `;
  }

  /** One branch of one target: the three axes, each its own control, plus its messages. */
  #renderBranch(target: DraftTarget, branch: "onMatch" | "onMismatch") {
    const actions = target[branch];

    const axis = <TChoice extends string>(
      label: string,
      hint: string,
      choices: readonly TChoice[],
      current: TChoice,
      apply: (value: TChoice) => void,
    ) => html`
      <umb-property-layout label=${this.#term(label)} description=${this.#term(hint)}>
        <uui-select
          slot="editor"
          label=${this.#term(label)}
          .value=${current}
          .options=${choices.map((value) => ({
            name: this.#term(`umbfyPropertyRules_choice_${value}`),
            value,
            selected: current === value,
          }))}
          @change=${(event: Event) => apply((event.target as HTMLSelectElement).value as TChoice)}
        ></uui-select>
      </umb-property-layout>
    `;

    return html`
      <div class="branch">
        <h5>
          <umb-localize
            key=${branch === "onMatch"
              ? "umbfyPropertyRules_whenMatched"
              : "umbfyPropertyRules_whenNotMatched"}
          ></umb-localize>
        </h5>

        ${axis(
          "umbfyPropertyRules_axisVisibility",
          "umbfyPropertyRules_axisVisibilityHint",
          VISIBILITY_CHOICES,
          actions.visibility,
          (visibility) => this.#patchActions(target.rowId, branch, { visibility }),
        )}
        ${axis(
          "umbfyPropertyRules_axisValidation",
          "umbfyPropertyRules_axisValidationHint",
          VALIDATION_CHOICES,
          actions.validation,
          (validation) => this.#patchActions(target.rowId, branch, { validation }),
        )}
        ${axis(
          "umbfyPropertyRules_axisEditability",
          "umbfyPropertyRules_axisEditabilityHint",
          EDITABILITY_CHOICES,
          actions.editability,
          (editability) => this.#patchActions(target.rowId, branch, { editability }),
        )}

        ${actions.validation === "required"
          ? html`
              <umb-property-layout
                label=${this.localize.term("umbfyPropertyRules_validationMessage")}
                description=${this.localize.term("umbfyPropertyRules_validationMessageHint")}
              >
                <uui-input
                  slot="editor"
                  .value=${actions.validationMessage}
                  label=${this.localize.term("umbfyPropertyRules_validationMessage")}
                  @input=${(event: Event) =>
                    this.#patchActions(target.rowId, branch, {
                      validationMessage: (event.target as HTMLInputElement).value,
                    })}
                ></uui-input>
              </umb-property-layout>
            `
          : nothing}
      </div>
    `;
  }

  /** The property chooser for one row: the chosen property, and the picker when asked for. */
  #renderPropertyChooser(
    kind: PickerRequest["kind"],
    rowId: string,
    selectedKey: string,
    property: PropertyDefinitionModel | undefined,
  ) {
    const open = this._picker?.kind === kind && this._picker.rowId === rowId;

    return html`
      <div class="chooser">
        <uui-button
          look=${property === undefined ? "placeholder" : "outline"}
          label=${property === undefined
            ? this.localize.term("umbfyPropertyRules_chooseProperty")
            : // The accessible name has to contain the visible text, which is the chosen
              // property's name and alias, or a voice-control user cannot activate the
              // button by saying what they see (WCAG 2.5.3, Label in Name).
              this.localize.term(
                "umbfyPropertyRules_changePropertyNamed",
                property.name,
                property.alias,
              )}
          @click=${() => {
            this._picker = open ? undefined : ({ kind, rowId } as PickerRequest);
          }}
        >
          ${property === undefined
            ? html`<umb-localize key="umbfyPropertyRules_chooseProperty"></umb-localize>`
            : html`<span class="chosen">${property.name}</span>
                <code>${property.alias}</code>`}
        </uui-button>

        ${open
          ? html`
              <umbfy-property-rules-property-picker
                .properties=${this._schema?.properties ?? []}
                .selected=${selectedKey === "" ? [] : [selectedKey]}
                @umbfy-property-selection-change=${(event: UmbfyPropertySelectionChangeEvent) => {
                  const key = event.selected[0];
                  if (key !== undefined) {
                    this.#applyPick(key);
                  }
                }}
              ></umbfy-property-rules-property-picker>
            `
          : nothing}
      </div>
    `;
  }

  #renderDiagnostics() {
    if (this._diagnostics.length === 0) {
      return nothing;
    }

    const errors = this._diagnostics.filter((entry) => entry.severity === "error");

    return html`
      <uui-box headline=${this.localize.term("umbfyPropertyRules_sectionDiagnostics")}>
        <p class="hint"><umb-localize key="umbfyPropertyRules_diagnosticsHint"></umb-localize></p>
        <ul class="diagnostics">
          ${repeat(
            this._diagnostics,
            (entry, index) => `${entry.code}:${index}`,
            (entry) => html`
              <li class=${entry.severity === "error" ? "is-error" : "is-warning"}>
                <uui-icon
                  name=${entry.severity === "error" ? "icon-alert" : "icon-info"}
                ></uui-icon>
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
        ${errors.length === 0
          ? nothing
          : html`<p class="hint">
              <umb-localize key="umbfyPropertyRules_errorsBlockSave"></umb-localize>
            </p>`}
      </uui-box>
    `;
  }

  #renderPreview(draft: RuleDraft) {
    const sources = draft.conditions
      .map((condition) => this.#property(condition.propertyKey))
      .filter((property): property is PropertyDefinitionModel => property !== undefined);

    return html`
      <uui-box headline=${this.localize.term("umbfyPropertyRules_sectionPreview")}>
        <uui-button
          look="secondary"
          label=${this.localize.term(
            this._showPreview ? "umbfyPropertyRules_hidePreview" : "umbfyPropertyRules_showPreview",
          )}
          @click=${() => {
            this._showPreview = !this._showPreview;
          }}
        ></uui-button>

        ${!this._showPreview
          ? nothing
          : html`
              <p class="hint"><umb-localize key="umbfyPropertyRules_previewHint"></umb-localize></p>
              ${sources.length === 0
                ? html`<p class="empty">
                    <umb-localize key="umbfyPropertyRules_previewNeedsConditions"></umb-localize>
                  </p>`
                : html`
                    <div class="preview-inputs">
                      ${repeat(
                        sources,
                        (property) => property.key,
                        (property) => html`
                          <umb-property-layout label=${property.name}>
                            <uui-input
                              slot="editor"
                              .value=${this._previewValues[property.key] ?? ""}
                              label=${property.name}
                              placeholder=${this.localize.term(
                                "umbfyPropertyRules_previewValuePlaceholder",
                              )}
                              @input=${(event: Event) => {
                                this._previewValues = {
                                  ...this._previewValues,
                                  [property.key]: (event.target as HTMLInputElement).value,
                                };
                              }}
                            ></uui-input>
                          </umb-property-layout>
                        `,
                      )}
                    </div>
                    ${this.#renderPreviewResult(draft)}
                  `}
            `}
      </uui-box>
    `;
  }

  #renderPreviewResult(draft: RuleDraft) {
    const states = this._previewStates;

    return html`
      <table class="preview">
        <thead>
          <tr>
            <th><umb-localize key="umbfyPropertyRules_properties"></umb-localize></th>
            <th><umb-localize key="umbfyPropertyRules_axisVisibility"></umb-localize></th>
            <th><umb-localize key="umbfyPropertyRules_axisValidation"></umb-localize></th>
            <th><umb-localize key="umbfyPropertyRules_axisEditability"></umb-localize></th>
          </tr>
        </thead>
        <tbody>
          ${repeat(
            draft.targets.filter((target) => target.propertyKey !== ""),
            (target) => target.rowId,
            (target) => {
              const state: ResolvedPropertyState | undefined = states.get(target.propertyKey);
              const property = this.#property(target.propertyKey);

              return html`
                <tr>
                  <td>${property?.name ?? target.propertyAlias}</td>
                  <td>
                    <umb-localize
                      key=${state?.hidden === true
                        ? "umbfyPropertyRules_previewHidden"
                        : "umbfyPropertyRules_previewVisible"}
                    ></umb-localize>
                  </td>
                  <td>
                    <umb-localize
                      key=${state?.required === true
                        ? "umbfyPropertyRules_previewRequired"
                        : "umbfyPropertyRules_previewOptional"}
                    ></umb-localize>
                  </td>
                  <td>
                    <umb-localize
                      key=${state?.writeDenied === true || state?.readOnly === true
                        ? "umbfyPropertyRules_previewLocked"
                        : "umbfyPropertyRules_previewEditable"}
                    ></umb-localize>
                  </td>
                </tr>
              `;
            },
          )}
        </tbody>
      </table>
    `;
  }

  #renderAdvanced(draft: RuleDraft) {
    return html`
      <uui-box headline=${this.localize.term("umbfyPropertyRules_sectionAdvanced")}>
        <uui-button
          look="secondary"
          label=${this.localize.term(
            this._showAdvanced
              ? "umbfyPropertyRules_hideAdvanced"
              : "umbfyPropertyRules_showAdvanced",
          )}
          @click=${() => {
            this._showAdvanced = !this._showAdvanced;
          }}
        ></uui-button>

        ${!this._showAdvanced
          ? nothing
          : html`
              <umb-property-layout
                label=${this.localize.term("umbfyPropertyRules_priority")}
                description=${this.localize.term("umbfyPropertyRules_priorityHint")}
              >
                <uui-input
                  slot="editor"
                  type="number"
                  .value=${String(draft.priority)}
                  label=${this.localize.term("umbfyPropertyRules_priority")}
                  @input=${(event: Event) => {
                    const parsed = Number.parseInt((event.target as HTMLInputElement).value, 10);
                    this.#patch({ priority: Number.isNaN(parsed) ? 0 : parsed });
                  }}
                ></uui-input>
              </umb-property-layout>
            `}
      </uui-box>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      uui-box {
        margin-bottom: var(--uui-size-space-4);
      }

      .hint,
      .empty {
        color: var(--uui-color-text-alt);
        margin: 0 0 var(--uui-size-space-3);
      }

      .rows {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
        margin-bottom: var(--uui-size-space-3);
      }

      .row {
        border: 1px solid var(--uui-color-divider-standalone);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-4);
      }

      .row-head {
        display: flex;
        align-items: start;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
      }

      .row-body {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-3);
      }

      .chooser {
        flex: 1;
        min-width: 0;
      }

      .chosen {
        font-weight: bold;
      }

      code {
        font-family: var(--uui-font-monospace, monospace);
        color: var(--uui-color-text-alt);
      }

      .branches {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr));
        gap: var(--uui-size-space-4);
        margin-top: var(--uui-size-space-3);
      }

      .branch {
        border-top: 2px solid var(--uui-color-divider-standalone);
        padding-top: var(--uui-size-space-2);
      }

      .branch h5 {
        margin: 0 0 var(--uui-size-space-2);
      }

      .warn,
      .failure {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        color: var(--uui-color-warning-contrast);
        margin-top: var(--uui-size-space-3);
      }

      .diagnostics {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
      }

      .diagnostics li {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
      }

      /* Severity is given in words as well, never by colour alone. */
      .severity {
        font-weight: bold;
      }

      .is-error .severity {
        color: var(--uui-color-danger);
      }

      .is-warning .severity {
        color: var(--uui-color-warning-contrast);
      }

      table.preview {
        width: 100%;
        border-collapse: collapse;
        margin-top: var(--uui-size-space-3);
      }

      table.preview th,
      table.preview td {
        text-align: start;
        padding: var(--uui-size-space-2);
        border-bottom: 1px solid var(--uui-color-divider);
      }
    `,
  ];
}

export { UmbfyPropertyRulesRuleEditorElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-property-rules-rule-editor": UmbfyPropertyRulesRuleEditorElement;
  }
}
