/**
 * Evaluates rules against one dataset and settles the result per property. Mirrors
 * `RuleEvaluator` in C#; the shared fixtures assert the two agree (ADR-0019 D6).
 *
 * Pure: no caching, no I/O, no clock. The runtime controller owns subscriptions and guard
 * application; this module only answers "given these values, what should each property
 * look like".
 */

import { normalizeValue, type NormalizedValue } from "./normalize.js";
import { evaluateOperator } from "./operators.js";
import {
  isConditionOperator,
  type PropertyActionSet,
  type PropertyReference,
  type PropertyRule,
  type ResolvedPropertyState,
  type RuleCondition,
  type RuleConditionGroup,
} from "./types.js";

/** Resolves a property reference to its current raw value. */
export type PropertyValueLookup = (reference: PropertyReference) => unknown;

/** Builds a lookup over a plain map of property key to raw value. */
export function lookupFrom(values: ReadonlyMap<string, unknown>): PropertyValueLookup {
  return (reference) => values.get(reference.propertyKey);
}

function normalizedFor(reference: PropertyReference, lookup: PropertyValueLookup): NormalizedValue {
  return normalizeValue(lookup(reference));
}

/** Evaluates one leaf condition. */
export function matchesCondition(condition: RuleCondition, lookup: PropertyValueLookup): boolean {
  // An operator this version does not know is treated as not matching rather than
  // defaulted, so a rule saved by a newer package does not fire the wrong branch.
  if (!isConditionOperator(condition.operator)) {
    return false;
  }

  return evaluateOperator(
    condition.operator,
    normalizedFor(condition.source, lookup),
    condition.values ?? [],
  );
}

/** Evaluates a condition group. */
export function matchesGroup(group: RuleConditionGroup, lookup: PropertyValueLookup): boolean {
  const conditions = group.conditions ?? [];
  const groups = group.groups ?? [];

  switch (group.logic) {
    case "or":
      // An empty Or group has nothing that can succeed, so it does not match. This is
      // deliberate and the opposite of And: it keeps a half-authored rule from firing.
      return (
        conditions.some((condition) => matchesCondition(condition, lookup)) ||
        groups.some((child) => matchesGroup(child, lookup))
      );

    case "not":
      return !allMatch(conditions, groups, lookup);

    case "and":
    default:
      // An empty And group matches, which makes an "always apply" rule expressible.
      return allMatch(conditions, groups, lookup);
  }
}

function allMatch(
  conditions: readonly RuleCondition[],
  groups: readonly RuleConditionGroup[],
  lookup: PropertyValueLookup,
): boolean {
  return (
    conditions.every((condition) => matchesCondition(condition, lookup)) &&
    groups.every((child) => matchesGroup(child, lookup))
  );
}

/** Evaluates a single rule's condition tree. */
export function matchesRule(rule: PropertyRule, lookup: PropertyValueLookup): boolean {
  return matchesGroup(rule.condition, lookup);
}

function isNoOp(actions: PropertyActionSet): boolean {
  return (
    (actions.visibility ?? "noChange") === "noChange" &&
    (actions.validation ?? "noChange") === "noChange" &&
    (actions.editability ?? "noChange") === "noChange" &&
    isBlank(actions.warningMessage) &&
    isBlank(actions.helpMessage)
  );
}

function isBlank(value: string | null | undefined): boolean {
  return value === null || value === undefined || value.trim() === "";
}

function initialState(reference: PropertyReference): ResolvedPropertyState {
  return {
    propertyKey: reference.propertyKey,
    alias: reference.alias,
    scope: reference.scope ?? "currentElement",
    hidden: false,
    writeDenied: false,
    readOnly: false,
    required: false,
    validationMessage: null,
    warningMessage: null,
    helpMessage: null,
    requiredByRuleId: null,
    requiredByRuleName: null,
    hiddenByRuleId: null,
    hiddenAndRequiredConflict: false,
  };
}

/**
 * Evaluates every rule for a dataset and settles the per-property outcome.
 *
 * Input order does not matter: rules are sorted by priority then id, so the client and the
 * server reach the same answer for the same rule set.
 *
 * @returns resolved state keyed by property key, for the properties any rule touched.
 */
export function resolveRules(
  rules: readonly PropertyRule[],
  lookup: PropertyValueLookup,
): Map<string, ResolvedPropertyState> {
  const states = new Map<string, ResolvedPropertyState>();

  // Lower priority first, so a higher-priority rule is applied later and therefore wins
  // any axis it sets. Id breaks ties for determinism.
  const ordered = rules
    .filter((rule) => rule.enabled)
    .slice()
    .sort((left, right) => left.priority - right.priority || compareIds(left.id, right.id));

  for (const rule of ordered) {
    const matched = matchesGroup(rule.condition, lookup);

    for (const target of rule.targets) {
      const actions = matched ? target.onMatch : target.onMismatch;
      if (isNoOp(actions)) {
        continue;
      }

      const key = target.property.propertyKey;
      const current = states.get(key) ?? initialState(target.property);
      states.set(key, apply(current, rule, actions));
    }
  }

  // Settle hidden-and-required last, once every rule has had its say. Doing it per rule
  // would misfire when a later rule un-hides the property.
  for (const [key, state] of states) {
    if (state.hidden && state.required) {
      states.set(key, { ...state, required: false, hiddenAndRequiredConflict: true });
    }
  }

  return states;
}

/**
 * Orders GUID strings the way the server's `Guid` comparison does for the fixture corpus:
 * the ids are lower-case canonical GUIDs, so an ordinal compare of the string matches a
 * byte-wise compare of the value.
 */
function compareIds(left: string, right: string): number {
  if (left === right) {
    return 0;
  }
  return left < right ? -1 : 1;
}

function apply(
  state: ResolvedPropertyState,
  rule: PropertyRule,
  actions: PropertyActionSet,
): ResolvedPropertyState {
  let next = state;

  switch (actions.visibility ?? "noChange") {
    case "hide":
      next = { ...next, hidden: true, hiddenByRuleId: rule.id };
      break;
    case "show":
      next = { ...next, hidden: false, hiddenByRuleId: null };
      break;
    default:
      break;
  }

  switch (actions.editability ?? "noChange") {
    case "disabled":
      next = { ...next, writeDenied: true, readOnly: false };
      break;
    case "readOnly":
      next = { ...next, writeDenied: true, readOnly: true };
      break;
    case "editable":
      next = { ...next, writeDenied: false, readOnly: false };
      break;
    default:
      break;
  }

  switch (actions.validation ?? "noChange") {
    case "required":
      next = {
        ...next,
        required: true,
        validationMessage: isBlank(actions.validationMessage)
          ? next.validationMessage
          : actions.validationMessage!,
        requiredByRuleId: rule.id,
        requiredByRuleName: rule.name,
      };
      break;
    case "optional":
      // Clearing a conditional requirement clears its message too, otherwise a stale
      // message would linger on a property that is no longer required.
      next = {
        ...next,
        required: false,
        validationMessage: null,
        requiredByRuleId: null,
        requiredByRuleName: null,
      };
      break;
    default:
      break;
  }

  if (!isBlank(actions.warningMessage)) {
    next = { ...next, warningMessage: actions.warningMessage! };
  }

  if (!isBlank(actions.helpMessage)) {
    next = { ...next, helpMessage: actions.helpMessage! };
  }

  return next;
}

/**
 * The property keys whose values can change what the runtime should apply: every condition
 * source, plus every target that a rule can make conditionally required.
 *
 * A target has to be included even though no condition reads it, because whether its
 * requirement is *met* depends on its own value. Watching only the sources would leave a
 * "please select a link" message on screen after the editor selected a link.
 */
export function relevantProperties(rules: readonly PropertyRule[]): Set<string> {
  const relevant = observedProperties(rules);

  for (const rule of rules) {
    if (!rule.enabled) {
      continue;
    }

    for (const target of rule.targets) {
      if (
        (target.onMatch.validation ?? "noChange") === "required"
        || (target.onMismatch.validation ?? "noChange") === "required"
      ) {
        relevant.add(target.property.propertyKey);
      }
    }
  }

  return relevant;
}

/** The set of property keys any of these rules observes, for incremental re-evaluation. */
export function observedProperties(rules: readonly PropertyRule[]): Set<string> {
  const observed = new Set<string>();

  const walk = (group: RuleConditionGroup): void => {
    for (const condition of group.conditions ?? []) {
      observed.add(condition.source.propertyKey);
    }
    for (const child of group.groups ?? []) {
      walk(child);
    }
  };

  for (const rule of rules) {
    if (rule.enabled) {
      walk(rule.condition);
    }
  }

  return observed;
}
