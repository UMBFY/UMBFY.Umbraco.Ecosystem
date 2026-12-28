/**
 * Maps the Management API wire shape onto the evaluator's model.
 *
 * Unknown enum spellings fall back to the inert value (`noChange`, `and`,
 * `currentElement`) rather than being guessed at, so a rule written by a newer version of
 * the package does nothing instead of doing the wrong thing.
 */

import type {
  ActionSetDocument,
  ConditionDocument,
  ConditionGroupDocument,
  PropertyRuleResponseModel,
  RuleTargetDocument,
} from "./wire-types.js";
import type {
  ConditionLogic,
  EditabilityAction,
  PropertyActionSet,
  PropertyReference,
  PropertyRule,
  PropertyScope,
  RuleCondition,
  RuleConditionGroup,
  RuleTarget,
  ValidationAction,
  VisibilityAction,
} from "../evaluation/types.js";

function scope(value: string | undefined): PropertyScope {
  return value === "currentBlockSettings" ? "currentBlockSettings" : "currentElement";
}

function logic(value: string | undefined): ConditionLogic {
  switch (value) {
    case "or":
      return "or";
    case "not":
      return "not";
    default:
      return "and";
  }
}

function visibility(value: string | undefined): VisibilityAction {
  return value === "show" || value === "hide" ? value : "noChange";
}

function validation(value: string | undefined): ValidationAction {
  return value === "required" || value === "optional" ? value : "noChange";
}

function editability(value: string | undefined): EditabilityAction {
  return value === "editable" || value === "disabled" || value === "readOnly" ? value : "noChange";
}

function reference(propertyKey: string, alias: string, rawScope: string | undefined): PropertyReference {
  return { propertyKey, alias, scope: scope(rawScope) };
}

function mapActions(document: ActionSetDocument | undefined): PropertyActionSet {
  if (document === undefined) {
    return {};
  }

  return {
    visibility: visibility(document.visibility),
    validation: validation(document.validation),
    editability: editability(document.editability),
    validationMessage: document.validationMessage ?? null,
    warningMessage: document.warningMessage ?? null,
    helpMessage: document.helpMessage ?? null,
  };
}

function mapCondition(document: ConditionDocument): RuleCondition {
  return {
    source: reference(document.propertyKey, document.propertyAlias, document.scope),
    operator: document.operator,
    values: document.values ?? [],
  };
}

function mapGroup(document: ConditionGroupDocument | undefined): RuleConditionGroup {
  if (document === undefined) {
    return { logic: "and" };
  }

  return {
    logic: logic(document.logic),
    conditions: (document.conditions ?? []).map(mapCondition),
    groups: (document.groups ?? []).map(mapGroup),
  };
}

function mapTarget(document: RuleTargetDocument): RuleTarget {
  return {
    property: reference(document.propertyKey, document.propertyAlias, document.scope),
    onMatch: mapActions(document.onMatch),
    onMismatch: mapActions(document.onMismatch),
  };
}

/** Maps one rule. */
export function mapRule(model: PropertyRuleResponseModel): PropertyRule {
  return {
    id: model.id,
    contentTypeKey: model.contentTypeKey,
    name: model.name,
    enabled: model.enabled,
    priority: model.priority,
    condition: mapGroup(model.specification?.condition),
    targets: (model.specification?.targets ?? []).map(mapTarget),
  };
}

/** Maps a list of rules. */
export function mapRules(models: readonly PropertyRuleResponseModel[]): PropertyRule[] {
  return models.map(mapRule);
}
