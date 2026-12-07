/**
 * The rule model, as the Management API serves it and as the evaluator consumes it.
 *
 * These names are the wire contract: they match the C# API models and the persisted
 * specification document. Adding a member is safe; renaming one is a breaking change to
 * stored rules (ADR-0019 D5).
 */

/** How a condition group combines its children. */
export type ConditionLogic = "and" | "or" | "not";

/** Which dataset a property reference resolves against. */
export type PropertyScope = "currentElement" | "currentBlockSettings";

/** Conditional visibility outcome. */
export type VisibilityAction = "noChange" | "show" | "hide";

/** Conditional validation outcome. */
export type ValidationAction = "noChange" | "required" | "optional";

/** Conditional editability outcome. */
export type EditabilityAction = "noChange" | "editable" | "disabled" | "readOnly";

/** The closed operator set. Mirrors `OperatorNames` in C#. */
export const CONDITION_OPERATORS = [
  "isEmpty",
  "isNotEmpty",
  "equals",
  "notEquals",
  "isTrue",
  "isFalse",
  "contains",
  "notContains",
  "startsWith",
  "endsWith",
  "matchesRegex",
  "greaterThan",
  "greaterThanOrEqual",
  "lessThan",
  "lessThanOrEqual",
  "between",
  "before",
  "after",
  "containsAny",
  "containsAll",
  "containsNone",
  "countEquals",
  "countGreaterThan",
  "countLessThan",
] as const;

/** One of the known operator wire names. */
export type ConditionOperator = (typeof CONDITION_OPERATORS)[number];

const OPERATOR_SET: ReadonlySet<string> = new Set(CONDITION_OPERATORS);

/**
 * Narrows an arbitrary string to a known operator. Unknown names are rejected rather
 * than defaulted, so a rule written by a newer version of the package is skipped instead
 * of silently evaluating as something else.
 */
export function isConditionOperator(value: string | undefined): value is ConditionOperator {
  return value !== undefined && OPERATOR_SET.has(value);
}

/** A reference to one property, keyed on its stable GUID. */
export interface PropertyReference {
  /** Stable property key. The persistent identifier. */
  readonly propertyKey: string;
  /** Property alias. For readability and recovery only; never the sole identifier. */
  readonly alias: string;
  /** Dataset the reference resolves against. Defaults to `currentElement`. */
  readonly scope?: PropertyScope;
}

/** One leaf condition. */
export interface RuleCondition {
  readonly source: PropertyReference;
  readonly operator: string;
  readonly values: readonly string[];
}

/** A condition group, nestable. */
export interface RuleConditionGroup {
  readonly logic: ConditionLogic;
  readonly conditions?: readonly RuleCondition[];
  readonly groups?: readonly RuleConditionGroup[];
}

/** What happens to one target property on one branch of a rule. */
export interface PropertyActionSet {
  readonly visibility?: VisibilityAction;
  readonly validation?: ValidationAction;
  readonly editability?: EditabilityAction;
  readonly validationMessage?: string | null;
  readonly warningMessage?: string | null;
  readonly helpMessage?: string | null;
}

/** One target property and its two branches. */
export interface RuleTarget {
  readonly property: PropertyReference;
  readonly onMatch: PropertyActionSet;
  readonly onMismatch: PropertyActionSet;
}

/** A whole rule. */
export interface PropertyRule {
  readonly id: string;
  readonly contentTypeKey: string;
  readonly name: string;
  readonly enabled: boolean;
  readonly priority: number;
  readonly condition: RuleConditionGroup;
  readonly targets: readonly RuleTarget[];
}

/**
 * The settled outcome for one property, after every applicable rule has been applied.
 * Mirrors `ResolvedPropertyState` in C#.
 */
export interface ResolvedPropertyState {
  readonly propertyKey: string;
  readonly alias: string;
  readonly scope: PropertyScope;
  readonly hidden: boolean;
  readonly writeDenied: boolean;
  readonly readOnly: boolean;
  readonly required: boolean;
  readonly validationMessage: string | null;
  readonly warningMessage: string | null;
  readonly helpMessage: string | null;
  readonly requiredByRuleId: string | null;
  readonly requiredByRuleName: string | null;
  readonly hiddenByRuleId: string | null;
  readonly hiddenAndRequiredConflict: boolean;
}
