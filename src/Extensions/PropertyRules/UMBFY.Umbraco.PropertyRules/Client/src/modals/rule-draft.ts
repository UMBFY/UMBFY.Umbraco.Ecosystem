/**
 * The editable shape of a rule while an administrator is working on it, and the conversions
 * to and from the API's wire shape.
 *
 * Pure and separate from the modal element on purpose: the interesting behaviour here is
 * the conversion and the default actions, and those are worth testing without a DOM.
 */

import type {
  ActionSetDocument,
  ConditionDocument,
  ConditionGroupDocument,
  PropertyDefinitionModel,
  PropertyRuleResponseModel,
  RuleTargetDocument,
} from "../api/wire-types.js";

/** Operators that take no comparison value. */
export const VALUELESS_OPERATORS = ["isEmpty", "isNotEmpty", "isTrue", "isFalse"] as const;

/** Operators that take exactly two comparison values. */
export const TWO_VALUE_OPERATORS = ["between"] as const;

/** How many comparison values an operator takes. */
export function valueArity(operator: string): 0 | 1 | 2 {
  if ((VALUELESS_OPERATORS as readonly string[]).includes(operator)) {
    return 0;
  }
  if ((TWO_VALUE_OPERATORS as readonly string[]).includes(operator)) {
    return 2;
  }
  return 1;
}

/** One editable condition row. */
export interface DraftCondition {
  /** Local row id, so Lit can keep rows stable while editing. */
  readonly rowId: string;
  propertyKey: string;
  propertyAlias: string;
  scope: "currentElement" | "currentBlockSettings";
  operator: string;
  values: string[];
}

/** One editable action set. Every axis defaults to leaving Umbraco alone. */
export interface DraftActions {
  visibility: "noChange" | "show" | "hide";
  validation: "noChange" | "required" | "optional";
  editability: "noChange" | "editable" | "disabled" | "readOnly";
  validationMessage: string;
  warningMessage: string;
  helpMessage: string;
}

/** One editable target row. */
export interface DraftTarget {
  readonly rowId: string;
  propertyKey: string;
  propertyAlias: string;
  scope: "currentElement" | "currentBlockSettings";
  onMatch: DraftActions;
  onMismatch: DraftActions;
}

/** The whole editable rule. */
export interface RuleDraft {
  id?: string;
  contentTypeKey: string;
  name: string;
  description: string;
  enabled: boolean;
  priority: number;
  logic: "and" | "or" | "not";
  conditions: DraftCondition[];
  targets: DraftTarget[];
  /** The version the edit started from, for optimistic concurrency. */
  version: number;
}

let rowCounter = 0;

function nextRowId(): string {
  rowCounter += 1;
  return `row-${rowCounter}`;
}

/** An action set that changes nothing. */
export function emptyActions(): DraftActions {
  return {
    visibility: "noChange",
    validation: "noChange",
    editability: "noChange",
    validationMessage: "",
    warningMessage: "",
    helpMessage: "",
  };
}

/**
 * The default action pair for a newly added target: show on match, hide otherwise.
 *
 * This is the shape nearly every rule wants, and stating both branches explicitly is what
 * makes a rule reversible — a rule that only acted on match would leave a property hidden
 * after the condition turned false.
 */
export function defaultTargetActions(): { onMatch: DraftActions; onMismatch: DraftActions } {
  return {
    onMatch: { ...emptyActions(), visibility: "show" },
    onMismatch: { ...emptyActions(), visibility: "hide" },
  };
}

/** A blank draft for a new rule. */
export function newDraft(contentTypeKey: string): RuleDraft {
  return {
    contentTypeKey,
    name: "",
    description: "",
    enabled: true,
    priority: 100,
    logic: "and",
    conditions: [],
    targets: [],
    version: 0,
  };
}

/** A condition row for a property, with an operator its editor actually supports. */
export function newCondition(property: PropertyDefinitionModel | undefined): DraftCondition {
  const operator = preferredOperator(property);

  return {
    rowId: nextRowId(),
    propertyKey: property?.key ?? "",
    propertyAlias: property?.alias ?? "",
    scope: "currentElement",
    operator,
    values: Array.from({ length: valueArity(operator) }, () => ""),
  };
}

/**
 * The operator to start a condition with. A True/False property almost always means
 * `isTrue`, which is the acceptance scenario; anything else starts on equality, and falls
 * back to a presence check when the editor supports neither.
 */
export function preferredOperator(property: PropertyDefinitionModel | undefined): string {
  const supported = property?.operators ?? [];

  for (const candidate of ["isTrue", "equals", "isNotEmpty"]) {
    if (supported.includes(candidate)) {
      return candidate;
    }
  }

  return supported[0] ?? "isNotEmpty";
}

/** A target row for a property. */
export function newTarget(property: PropertyDefinitionModel | undefined): DraftTarget {
  return {
    rowId: nextRowId(),
    propertyKey: property?.key ?? "",
    propertyAlias: property?.alias ?? "",
    scope: "currentElement",
    ...defaultTargetActions(),
  };
}

function toDraftActions(document: ActionSetDocument | undefined): DraftActions {
  const base = emptyActions();
  if (document === undefined) {
    return base;
  }

  return {
    visibility: (document.visibility as DraftActions["visibility"]) ?? base.visibility,
    validation: (document.validation as DraftActions["validation"]) ?? base.validation,
    editability: (document.editability as DraftActions["editability"]) ?? base.editability,
    validationMessage: document.validationMessage ?? "",
    warningMessage: document.warningMessage ?? "",
    helpMessage: document.helpMessage ?? "",
  };
}

function toWireActions(actions: DraftActions): ActionSetDocument {
  // Blank text fields are sent as null, not as "", so an unset message never overwrites
  // the localized default with an empty string.
  return {
    visibility: actions.visibility,
    validation: actions.validation,
    editability: actions.editability,
    validationMessage: actions.validationMessage.trim() === "" ? null : actions.validationMessage.trim(),
    warningMessage: actions.warningMessage.trim() === "" ? null : actions.warningMessage.trim(),
    helpMessage: actions.helpMessage.trim() === "" ? null : actions.helpMessage.trim(),
  };
}

/**
 * Flattens a stored rule into the editor's model.
 *
 * The editor exposes one level of conditions; a rule with nested groups, which the engine
 * supports and an import may contain, is flattened with its nested leaves appended so the
 * author can still see and edit every condition rather than losing the ones the UI has no
 * row for.
 */
export function toDraft(model: PropertyRuleResponseModel): RuleDraft {
  const root = model.specification?.condition;

  const collect = (group: ConditionGroupDocument | undefined): ConditionDocument[] => {
    if (group === undefined) {
      return [];
    }
    return [
      ...(group.conditions ?? []),
      ...(group.groups ?? []).flatMap((child) => collect(child)),
    ];
  };

  return {
    id: model.id,
    contentTypeKey: model.contentTypeKey,
    name: model.name,
    description: model.description ?? "",
    enabled: model.enabled,
    priority: model.priority,
    logic: (root?.logic as RuleDraft["logic"]) ?? "and",
    conditions: collect(root).map((condition) => ({
      rowId: nextRowId(),
      propertyKey: condition.propertyKey,
      propertyAlias: condition.propertyAlias,
      scope: (condition.scope as DraftCondition["scope"]) ?? "currentElement",
      operator: condition.operator,
      values: [...(condition.values ?? [])],
    })),
    targets: (model.specification?.targets ?? []).map((target) => ({
      rowId: nextRowId(),
      propertyKey: target.propertyKey,
      propertyAlias: target.propertyAlias,
      scope: (target.scope as DraftTarget["scope"]) ?? "currentElement",
      onMatch: toDraftActions(target.onMatch),
      onMismatch: toDraftActions(target.onMismatch),
    })),
    version: model.version,
  };
}

/** The write model the API expects. */
export function toWriteModel(draft: RuleDraft): Record<string, unknown> {
  const targets: RuleTargetDocument[] = draft.targets.map((target) => ({
    propertyKey: target.propertyKey,
    propertyAlias: target.propertyAlias,
    scope: target.scope,
    onMatch: toWireActions(target.onMatch),
    onMismatch: toWireActions(target.onMismatch),
  }));

  return {
    id: draft.id,
    contentTypeKey: draft.contentTypeKey,
    name: draft.name.trim(),
    description: draft.description.trim() === "" ? null : draft.description.trim(),
    enabled: draft.enabled,
    priority: draft.priority,
    version: draft.version,
    specification: {
      condition: {
        logic: draft.logic,
        conditions: draft.conditions.map(
          (condition): ConditionDocument => ({
            propertyKey: condition.propertyKey,
            propertyAlias: condition.propertyAlias,
            scope: condition.scope,
            operator: condition.operator,
            // Only the values the operator actually takes, so a leftover value from an
            // earlier operator choice is not persisted.
            values: condition.values.slice(0, valueArity(condition.operator)),
          }),
        ),
        groups: [],
      },
      targets,
    },
  };
}

/**
 * Whether the draft is complete enough to save. Deliberately permissive: the server's
 * validator is the authority and reports warnings the author should see rather than be
 * blocked by, so this only catches what would make the request meaningless.
 */
export function canSave(draft: RuleDraft): boolean {
  if (draft.name.trim() === "") {
    return false;
  }

  if (draft.targets.length === 0 || draft.targets.some((target) => target.propertyKey === "")) {
    return false;
  }

  return !draft.conditions.some(
    (condition) =>
      condition.propertyKey === ""
      || condition.values.slice(0, valueArity(condition.operator)).some((value) => value.trim() === ""),
  );
}

/** Keeps a condition's value slots in step with the operator the author picked. */
export function applyOperator(condition: DraftCondition, operator: string): DraftCondition {
  const arity = valueArity(operator);
  const values = Array.from({ length: arity }, (_, index) => condition.values[index] ?? "");

  return { ...condition, operator, values };
}
